namespace StopConvoy
{
    // Must match ProjectSettings/TagManager (written by Editor/ProjectSetup.cs).
    // Collision matrix: Projectile<->Enemy and Enemy<->Core only.
    public static class Layers
    {
        public const int Enemy = 6;
        public const int Projectile = 7;
        public const int Core = 8;

        public const int EnemyMask = 1 << Enemy;
    }

    // 2D sorting layers, back to front: Default (floor, road, walls, core, turret) -> Units (vehicles) -> Fx
    // (bullets, particles, HP bars, numbers). Units get their own global light so trucks read clearly
    // against the dark arena. Written by Editor/ProjectSetup.cs.
    public static class SortLayers
    {
        public const string UnitsName = "Units";
        public const string FxName = "Fx";
        public static readonly int Default = UnityEngine.SortingLayer.NameToID("Default");
        public static readonly int Units = UnityEngine.SortingLayer.NameToID(UnitsName);
        public static readonly int Fx = UnityEngine.SortingLayer.NameToID(FxName);
    }
}
