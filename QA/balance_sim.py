"""Approximate coverage and first-breach model. The Unity player is authoritative for campaign outcomes."""
import argparse
import csv
import heapq
import math
import re
from dataclasses import dataclass, replace
from functools import lru_cache
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "Assets"


def read(path):
    return (ASSETS / path).read_text(encoding="utf-8-sig")


def field(source, key, cast=float):
    return cast(re.search(rf"^\s*{re.escape(key)}: ([^\r\n]+)", source, re.M)[1])


def code_number(source, pattern, cast=int):
    return cast(re.search(pattern, source)[1])


@dataclass(frozen=True)
class Tower:
    name: str
    cost: int
    radius: float
    rate: float
    damage: int

    @property
    def dps(self):
        return self.rate * self.damage


@dataclass(frozen=True)
class Rules:
    towers: tuple
    plots: tuple
    path: tuple
    waves: int
    count: int
    gold: int
    reward: int
    runner_bonus: int
    armor_bonus: int
    clear_bonus: int
    enemy_hp: int
    enemy_speed: float
    bullet_speed: float
    bullet_life: float
    sell_percent: int
    wave_cadence: tuple
    require_coverage: bool
    armor_preview: bool


def load_rules():
    scene = read("Scenes/SampleScene.unity")
    docs = dict(re.findall(r"^--- !u!\d+ &(-?\d+)[^\n]*\n(.*?)(?=^--- |\Z)", scene, re.M | re.S))
    start = re.search(r"^  StartPoint: \{fileID: (\d+)\}\n  path:\n((?:  - \{fileID: \d+\}\n)+)", scene, re.M)

    def xy(doc):
        return tuple(map(float, re.search(r"m_LocalPosition: \{x: ([^,]+), y: ([^,]+),", doc).groups()))

    path = tuple(xy(docs[key]) for key in [start[1], *re.findall(r"fileID: (\d+)", start[2])])
    plots = []
    plot_guid = field(read("Art/Prefabs/Plot.prefab.meta"), "guid", str)
    for doc in docs.values():
        if not doc.startswith("PrefabInstance:") or f"m_SourcePrefab: {{fileID: 100100000, guid: {plot_guid}" not in doc:
            continue
        props = dict(re.findall(r"propertyPath: (\S+)\n\s+value: (.+)", doc))
        plots.append((props["m_Name"], (float(props.get("m_LocalPosition.x", 0)), float(props.get("m_LocalPosition.y", 0)))))
    plots.sort(key=lambda plot: int(re.search(r"\d+", plot[0])[0]) if re.search(r"\d+", plot[0]) else 0)

    guid_to_prefab = {field(p.read_text(encoding="utf-8-sig"), "guid", str): p.with_suffix("").read_text(encoding="utf-8-sig")
                      for p in (ASSETS / "Art/Prefabs").glob("*.prefab.meta")}
    towers = []
    cards = re.search(r"^  towers:\n((?:  - name:.*\n    cost:.*\n    prefab:.*\n)+)", scene, re.M)
    if cards is None:
        cards = [None, read("Resources/DefaultTowerCatalog.asset")]
    for name, cost, guid in re.findall(r"- name: (.+)\n    cost: (\d+)\n    prefab: .*?guid: ([a-f0-9]+)", cards[1]):
        prefab = guid_to_prefab[guid]
        if "  bulletPrefab:" not in prefab:
            continue  # These combat strategies only buy towers that shoot.
        bullet_ref = field(prefab, "bulletPrefab", str)
        bullet = guid_to_prefab[re.search(r"guid: ([a-f0-9]+)", bullet_ref)[1]]
        bonus = re.search(r"bonusDamage: (\d+)", prefab)
        towers.append(Tower(name, int(cost), field(prefab, "targetingRange"), field(prefab, "bps"),
                            field(bullet, "bulletDamage", int) + (int(bonus[1]) if bonus else 0)))
    level = read("Code/Scripts/LevelManager.cs")
    health = read("Code/Scripts/Health.cs")
    spawner = read("Code/Scripts/EnemySpawner.cs")
    plot = read("Code/Scripts/Plot.cs")
    enemy_guid = re.search(r"enemyPrefabs:\n  - .*?guid: ([a-f0-9]+)", scene)[1]
    enemy = guid_to_prefab[enemy_guid]
    cadence = {wave: (float(avg), int(size), float(within)) for wave, avg, size, within in
               re.findall(r"(\d+|_) => \(([\d.]+)f, (\d+), ([\d.]+)f\)", spawner)}
    waves = field(scene, "totalWaves", int)
    sell = re.search(r"const int SellRefundPercent = (\d+);", plot)
    return Rules(tuple(towers), tuple(plots), path, waves,
                 field(scene, "baseEnemies", int), code_number(level, r"currency = (\d+);"),
                 field(enemy, "currencyWorth", int),
                 code_number(health, r"if \(runner\) currencyWorth \+= (\d+);"),
                 code_number(health, r"if \(armorHealth > 0\) currencyWorth \+= (\d+);"),
                 code_number(spawner, r"IncreaseCurrency\((\d+)\)"), field(enemy, "hitPoints", int),
                 field(enemy, "MoveSpeed"), field(bullet, "bulletSpeed"), field(bullet, "lifeTime"),
                 int(sell[1]) if sell else 0,
                 tuple(cadence.get(str(wave), cadence["_"]) for wave in range(1, waves + 1)),
                 "IsPathInRange" in plot, "CurrentWave == 3 && spawnedThisWave % 6 == 0" in spawner)


def baseline(rules):
    """Original balance values before this audit, on the same saved map."""
    return replace(rules, towers=(Tower("Basic Turret", 100, 3, 1, 1),
                                  Tower("Sniper Turret", 150, 10, 0.5, 2)),
                   gold=200, reward=9, runner_bonus=0, armor_bonus=2, clear_bonus=18, enemy_hp=2,
                   enemy_speed=2.45, bullet_speed=5, bullet_life=3, sell_percent=0,
                   wave_cadence=tuple((max(0.42, 1.42 - 0.1 * i), 1, 0) for i in range(rules.waves)),
                   require_coverage=False, armor_preview=False)


def sample_path(path, step):
    points = []
    remainder = 0.0
    for start, end in zip(path, path[1:]):
        length = math.dist(start, end)
        while remainder < length:
            fraction = remainder / length
            points.append(tuple(a + (b - a) * fraction for a, b in zip(start, end)))
            remainder += step
        remainder -= length
    return points


def distance_to_path(point, path):
    px, py = point
    distances = []
    for (ax, ay), (bx, by) in zip(path, path[1:]):
        dx, dy = bx - ax, by - ay
        length_squared = dx * dx + dy * dy
        fraction = 0 if not length_squared else ((px - ax) * dx + (py - ay) * dy) / length_squared
        fraction = min(1, max(0, fraction))
        distances.append(math.hypot(px - ax - fraction * dx, py - ay - fraction * dy))
    return min(distances)


class Model:
    def __init__(self, rules, dt, incidental=True):
        self.rules = rules
        self.dt = dt
        self.incidental = incidental
        self.positions = sample_path(rules.path, rules.enemy_speed * dt)
        self.distances = [tuple(math.dist(plot, pos) for pos in self.positions) for _, plot in rules.plots]
        self.coverage = [[sum((tower.radius >= distance) << age for age, distance in enumerate(distances))
                          for distances in self.distances] for tower in rules.towers]
        self.plot_distances = [distance_to_path(position, rules.path) for _, position in rules.plots]
        self.options = [(kind, plot) for kind, tower in enumerate(rules.towers)
                        for plot, distance in enumerate(self.plot_distances)
                        if not rules.require_coverage or distance < tower.radius]
        self.flight = lru_cache(maxsize=None)(self.flight)

    def flight(self, plot, age):
        # Discrete homing from plot center to the intended enemy. No incidental collisions.
        x, y = self.rules.plots[plot][1]
        stride = self.rules.bullet_speed * self.dt
        for delay in range(1, int(self.rules.bullet_life / self.dt) + 1):
            if age + delay >= len(self.positions):
                break
            px, py = self.positions[age + delay]
            distance = math.hypot(px - x, py - y)
            if distance <= stride + 0.50:
                return delay
            x += (px - x) * stride / distance
            y += (py - y) * stride / distance
        return None

    def move_bullets(self, bullets, positions, tick, impacts):
        survivors = []
        stride = self.rules.bullet_speed * self.dt
        for x, y, vx, vy, target, damage, expiry in bullets:
            if tick > expiry:
                continue
            if target in positions:
                px, py = positions[target]
                distance = math.hypot(px - x, py - y)
                if distance > 0:
                    vx, vy = (px - x) * stride / distance, (py - y) * stride / distance
            x += vx
            y += vy
            # Use combined collider radii and allow a nearby enemy to intercept a shot.
            contacts = ((enemy, (px - x) ** 2 + (py - y) ** 2) for enemy, (px, py) in positions.items()
                        if abs(px - x) <= 0.52 and abs(py - y) <= 0.52)
            enemy, distance_squared = min(contacts, key=lambda contact: contact[1], default=(None, math.inf))
            if distance_squared <= 0.52 ** 2:
                heapq.heappush(impacts, (tick, enemy, damage))
            else:
                survivors.append((x, y, vx, vy, target, damage, expiry))
        return survivors

    def choose(self, gold, built, only=None, worst=False, wave=1):
        occupied = {plot for _, plot in built}
        strongest = 0
        for kind, plot in built:
            strongest |= self.coverage[kind][plot]
        options = [option for option in self.options if option[1] not in occupied
                   and self.rules.towers[option[0]].cost <= gold and (only is None or option[0] == only)]
        if not options:
            return None

        def score(option):
            kind, plot = option
            covered = self.coverage[kind][plot]
            tower = self.rules.towers[kind]
            health = self.rules.enemy_hp + self.extra_health(wave)
            useful_dps = health * tower.rate / math.ceil(health / tower.damage)
            # Reward coverage and overlapping fire, with a preference for unused stretches.
            total = bin(covered).count("1")
            fresh = bin(covered & ~strongest).count("1")
            return useful_dps * (total + fresh * 0.12) / tower.cost

        return (min if worst else max)(options, key=score)

    def extra_health(self, wave):
        if self.rules.armor_preview:
            return 1 + (wave - 6) // 3 if wave >= 6 else 0
        return 2 + (wave - 7) // 3 if wave >= 7 else 0

    def wave(self, wave, built, timers, stop_on_breach=True):
        rules = self.rules
        index = wave - 1
        count = rules.count + 3 * index + index * index // 8
        interval, size, within = rules.wave_cadence[index]
        spawns, next_spawn = [], 0.0
        for i in range(count):
            spawns.append(round(next_spawn / self.dt))
            abreast = 3 if size >= 12 else 2 if size == 8 else 1
            next_spawn += within * abreast - 0.09 * (abreast - 1) if (i + 1) % abreast == 0 else 0.09
            if (i + 1) % size == 0:
                next_spawn += size * (interval - within)
        active, impacts, bullets = {}, [], []
        selected = [None] * len(built)
        kills = leaks = earned = dealt = 0
        extra_hp = self.extra_health(wave)
        next_enemy = 0
        for tick in range(spawns[-1] + len(self.positions) + 1):
            if next_enemy < count and tick == spawns[next_enemy]:
                ordinal = next_enemy + 1
                armored = (rules.armor_preview and wave == 3 and ordinal % 6 == 0) or (wave >= 4 and ordinal % 4 == 0)
                runner = rules.armor_preview and wave >= 4 and ordinal % 6 == 1
                # The historical baseline paid three fewer coins on late waves.
                late_penalty = 3 if not rules.armor_preview and wave >= 7 else 0
                reward = rules.reward - late_penalty + rules.armor_bonus * armored + rules.runner_bonus * runner
                armor_hp = 3 if rules.armor_preview and wave >= 4 else 2
                active[next_enemy] = [rules.enemy_hp + extra_hp + armor_hp * armored - int(runner and extra_hp > 0), reward]
                next_enemy += 1
            if self.incidental and bullets:
                positions = {enemy: self.positions[tick - spawns[enemy]] for enemy in active
                             if tick - spawns[enemy] < len(self.positions)}
                bullets = self.move_bullets(bullets, positions, tick, impacts)
            while impacts and impacts[0][0] <= tick:
                _, enemy, damage = heapq.heappop(impacts)
                if enemy in active:
                    dealt += min(active[enemy][0], damage)
                    active[enemy][0] -= damage
                    if active[enemy][0] <= 0:
                        earned += active.pop(enemy)[1]
                        kills += 1
            if active and tick - spawns[next(iter(active))] >= len(self.positions):
                del active[next(iter(active))]
                leaks += 1
                if stop_on_breach:
                    break
            if not active:
                if next_enemy == count:
                    break
                continue
            age_bits = {enemy: 1 << (tick - spawns[enemy]) for enemy in active}
            for slot, (kind, plot) in enumerate(built):
                coverage = self.coverage[kind][plot]
                target = selected[slot]
                if not coverage & age_bits.get(target, 0):
                    selected[slot] = next((enemy for enemy, bit in age_bits.items() if coverage & bit), None)
                    continue
                timers[slot] += self.dt
                if timers[slot] + 1e-8 < 1 / rules.towers[kind].rate:
                    continue
                timers[slot] = 0.0
                damage = rules.towers[kind].damage
                if self.incidental:
                    x, y = rules.plots[plot][1]
                    bullets.append((x, y, 0.0, 0.0, target, damage, tick + int(rules.bullet_life / self.dt)))
                else:
                    delay = self.flight(plot, tick - spawns[target])
                    if delay is not None:
                        heapq.heappush(impacts, (tick + delay, target, damage))
        return count, kills, leaks, earned, dealt, round(tick * self.dt, 2)

    def run(self, strategy, limit, measure_difficulty=False):
        rules = self.rules
        gold = rules.gold
        built, timers, rows = [], [], []
        for wave in range(1, limit + 1):
            without_buying = None
            if measure_difficulty:
                # Keep the actual layout and cooldowns, but replay this wave with no new spending.
                _, _, without_buying, _, _, _ = self.wave(wave, built, timers.copy(), stop_on_breach=False)
            before, bought, refund = gold, [], 0
            if wave == 1 and strategy in ("weak-opening", "recover-opening"):
                # Spend the full budget on two legal purchases at the least useful plots.
                for _ in range(2):
                    option = self.choose(gold, built, only=0, worst=True)
                    if option is not None:
                        built.append(option)
                        timers.append(0.0)
                        bought.append(option)
                        gold -= rules.towers[0].cost
                if strategy == "recover-opening" and rules.sell_percent:
                    refund = len(built) * (rules.towers[0].cost * rules.sell_percent // 100)
                    gold += refund
                    built.clear()
                    timers.clear()
            if wave == 1 and strategy == "mistake":
                # One misplaced Basic. Sell it when supported, then rebuild on a useful plot.
                option = self.choose(gold, built, only=0, worst=True)
                if option is not None:
                    gold -= rules.towers[0].cost
                    bought.append(option)
                    if rules.sell_percent:
                        refund = rules.towers[0].cost * rules.sell_percent // 100
                        gold += refund
                    else:
                        built.append(option)
                        timers.append(0.0)
            purchases = 1 if strategy == "lean" or (strategy == "mistake" and wave <= 3) else len(rules.plots)
            for _ in range(purchases):
                if wave == 1 and strategy in ("weak-opening", "recover-opening") and not refund:
                    break
                if wave == 10 and strategy == "late-mistake":
                    break
                if strategy == "efficient":
                    # Preserve cash when the current build already clears the entire wave.
                    _, _, projected_leaks, _, _, _ = self.wave(wave, built, timers.copy())
                    if projected_leaks == 0:
                        break
                only = {"basic": 0, "sniper": 1}.get(strategy)
                if strategy in ("mixed", "late-mistake"):
                    basics = sum(kind == 0 for kind, _ in built)
                    preferred = int(basics >= len(built) - basics)
                    option = self.choose(gold, built, only=preferred, wave=wave)
                    if option is None:
                        option = self.choose(gold, built, wave=wave)
                else:
                    option = self.choose(gold, built, only=only, wave=wave)
                if option is None:
                    break
                kind, _ = option
                gold -= rules.towers[kind].cost
                bought.append(option)
                built.append(option)
                timers.append(0.0)
            cash = gold
            count, kills, leaks, earned, dealt, seconds = self.wave(wave, built, timers)
            result = "LOSS" if leaks else ("WIN" if wave == rules.waves else "CLEAR")
            bonus = rules.clear_bonus if result == "CLEAR" else 0
            gold += earned + bonus
            rows.append(dict(strategy=strategy, wave=wave, enemies=count, kills=kills, leaks=leaks, result=result,
                             gold_start=before, spent=before + refund - cash, refund=refund, gold_after_build=cash,
                             rewards=earned, bonus=bonus, gold_end=gold, damage=dealt, towers=len(built), combat_seconds=seconds,
                             purchases="; ".join(f"{rules.towers[k].name} @ {rules.plots[p][0]}" for k, p in bought)))
            if without_buying is not None:
                rows[-1]["leaks_without_buying"] = without_buying
            if result == "LOSS":
                break
        return rows


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--waves", type=int, help="Defaults to all waves configured in the scene.")
    parser.add_argument("--baseline", action="store_true", help="Use original balance instead of current Unity values.")
    parser.add_argument("--step", type=float, default=0.02, choices=(0.02, 0.025, 0.04, 0.05))
    parser.add_argument("--csv", type=Path, help="Optional per-wave ledger output.")
    parser.add_argument("--difficulty", action="store_true", help="Replay every wave without its new purchases.")
    parser.add_argument("--target-only", action="store_true", help="Use guided rounds in the historical baseline too.")
    args = parser.parse_args()
    rules = load_rules()
    if args.baseline:
        rules = baseline(rules)
    limit = rules.waves if args.waves is None else args.waves
    if not 1 <= limit <= rules.waves:
        parser.error(f"--waves must be between 1 and {rules.waves}")
    model = Model(rules, args.step, args.baseline and not args.target_only)
    track = sum(math.dist(a, b) for a, b in zip(rules.path, rules.path[1:]))
    print(f"{len(rules.plots)} plots, {track:.2f} units, {track / rules.enemy_speed:.2f}s transit, {limit} waves")
    for kind, tower in enumerate(rules.towers):
        coverage = sorted(bin(mask).count("1") * args.step for mask in model.coverage[kind])
        unreachable = sum(distance >= tower.radius for distance in model.plot_distances)
        print(f"{tower.name}: {tower.cost}g, {tower.damage} dmg x {tower.rate}/s, range {tower.radius}, "
              f"DPS {tower.dps:.3f}, DPS/g {tower.dps / tower.cost:.5f}, "
              f"median/best coverage {coverage[len(coverage) // 2]:.2f}/{coverage[-1]:.2f}s, "
              f"{unreachable} plots cannot reach path")
    all_rows = []
    strategies = ("greedy", "efficient", "mixed", "basic", "sniper", "lean",
                  "mistake", "late-mistake", "weak-opening", "recover-opening")
    for strategy in strategies:
        rows = model.run(strategy, limit, args.difficulty)
        all_rows.extend(rows)
        last = rows[-1]
        print(f"\n{strategy}: {last['result']} at wave {last['wave']}, "
              f"{last['gold_end']}g, {last['towers']} towers")
        for row in rows:
            if row["wave"] in {1, 5, 7, 10, 11, limit, last["wave"]}:
                print("  W{wave:02} {result:5} {kills:2}/{enemies:2} kills, {leaks:2} leaks | "
                      "{gold_start:4} start - {spent:3} spent + {refund:2} refund + "
                      "{rewards:3} kills + {bonus:2} bonus = {gold_end:4}g | {purchases}".format(**row))
        if args.difficulty:
            print("  Leaks without buying this wave: " + ", ".join(
                f"W{row['wave']}={row['leaks_without_buying']}/{row['enemies']}" for row in rows))
    if args.csv:
        with args.csv.open("w", encoding="utf-8-sig", newline="") as output:
            writer = csv.DictWriter(output, fieldnames=all_rows[0])
            writer.writeheader()
            writer.writerows(all_rows)


if __name__ == "__main__":
    main()
