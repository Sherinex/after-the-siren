using UnityEngine;

public sealed class TowerCatalog : ScriptableObject
{
    [SerializeField] private Tower[] towers;

    public Tower[] Towers => towers;
}
