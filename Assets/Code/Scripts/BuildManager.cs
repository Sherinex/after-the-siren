using UnityEngine;

public class BuildManager : MonoBehaviour
{
    public static BuildManager main { get; private set; }

    [Header("References")]
    [SerializeField] private Tower[] towers;
    private int selectedTower = 0;

    private void Awake()
    {
        main = this;
        if (towers == null || towers.Length == 0)
        {
            TowerCatalog catalog = Resources.Load<TowerCatalog>("DefaultTowerCatalog");
            if (catalog != null)
            {
                towers = catalog.Towers;
            }
        }
    }

    private void OnEnable() => main = this;

    private void OnDisable()
    {
        if (main == this) main = null;
    }

    public Tower GetTower(int index)
    {
        return towers != null && index >= 0 && index < towers.Length && Campaign.AllowsTower(index)
            ? towers[index] : null;
    }

    internal Tower FindTowerDefinition(GameObject instance)
    {
        if (towers == null) return null;
        foreach (Tower definition in towers)
        {
            if (definition?.prefab != null && instance.name == definition.prefab.name + "(Clone)")
                return definition;
        }
        return null;
    }

    public Tower GetSelectedTower() => GetTower(selectedTower);

    public void SetSelectedTower(int index)
    {
        Tower tower = GetTower(index);
        if (tower != null && tower.prefab != null)
        {
            selectedTower = index;
        }
    }
}
