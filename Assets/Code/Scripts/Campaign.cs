using UnityEngine;
using UnityEngine.SceneManagement;

public static class Campaign
{
    public const string FrontScene = "CommandPost";
    public const string BattleScene = "SampleScene";
    public const int LevelCount = 3;
    private const string ClearedKey = "Campaign.Cleared";
#if UNITY_EDITOR
    public const string PreviewKey = "AfterTheSiren.PlayLevelThree";
    public static bool IsPreview => UnityEditor.SessionState.GetBool(PreviewKey, false);
#endif

    public static int Level { get; private set; } = 1;
    public static bool ShowMapOnArrival { get; private set; }
    public static int Cleared => Mathf.Clamp(PlayerPrefs.GetInt(ClearedKey), 0, LevelCount);
    public static int LastAvailable => Mathf.Min(LevelCount, Cleared + 1);
    public static bool Runners => Level >= 2;
    public static bool Armor => Level >= 3;
    public static int WaveLimit(int original) => Level == 3 ? original : Mathf.Min(original, Level * 4);
    public static string NameOf(int level) => level switch
    {
        1 => "Motor Pool",
        2 => "Freight Yard",
        _ => "Last Checkpoint"
    };

    // Catalog order: Basic, Sniper, Frost, Gold Pump.
    public static bool AllowsTower(int slot) => slot switch
    {
        0 or 3 => true,
        1 => Armor,
        2 => Level >= 2,
        _ => false
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        Level = 1;
#if UNITY_EDITOR
        if (IsPreview) Level = LevelCount;
#endif
        ShowMapOnArrival = false;
    }

    public static bool Select(int level)
    {
        if (level < 1 || level > LastAvailable) return false;
        Level = level;
        return true;
    }

    public static void RecordVictory()
    {
#if UNITY_EDITOR
        if (IsPreview) return;
#endif
        if (Level <= Cleared) return;
        PlayerPrefs.SetInt(ClearedKey, Level);
        PlayerPrefs.Save();
    }

    public static void ReturnToMap()
    {
        ShowMapOnArrival = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(FrontScene);
    }
}
