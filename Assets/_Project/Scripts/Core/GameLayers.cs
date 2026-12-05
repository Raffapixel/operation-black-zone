namespace BlackZone
{
    /// <summary>
    /// Physics layers. User layers 8-31 can be assigned by index without being named in
    /// Project Settings, so the prototype needs no manual layer setup. Name them
    /// (Wall, Cover, Actor) in Tags and Layers for readability in the editor.
    /// </summary>
    public static class GameLayers
    {
        public const int Wall = 8;   // blocks movement, bullets and vision
        public const int Cover = 9;  // low cover: blocks movement and (far) bullets, NOT vision
        public const int Actor = 10; // people
        public const int Smoke = 11; // smoke clouds: block vision only

        public const int WallMask = 1 << Wall;
        public const int CoverMask = 1 << Cover;
        public const int ActorMask = 1 << Actor;
        public const int SmokeMask = 1 << Smoke;

        public const int MoveBlockMask = WallMask | CoverMask;
        public const int ShotMask = WallMask | CoverMask | ActorMask;
        public const int VisionMask = WallMask | SmokeMask;
    }

    /// <summary>Sprite sorting orders (single sorting layer).</summary>
    public static class SortOrder
    {
        public const int Floor = -100;
        public const int Decals = -90;
        public const int Corpses = -80;
        public const int Grenades = -10;
        public const int Tracers = 0;
        public const int Fog = 50;
        public const int Actors = 60;      // visibility is handled by toggling, so actors draw above the fog
        public const int ActorEffects = 65;
        public const int Canopy = 70;
        public const int Indicators = 80;
    }
}
