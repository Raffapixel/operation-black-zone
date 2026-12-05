using UnityEngine;

namespace BlackZone
{
    public enum HeadStyle { Helmet, Cap, Hair, Balaclava }
    public enum OperatorRole { Pointman, Breacher, Heavy, Negotiator, Marksman, Medic }
    public enum ArmorType { Light, Medium, Heavy }
    public enum TacticalType { Flashbang, Smoke }

    /// <summary>How a person looks from above. Drawn procedurally by <see cref="ProceduralArt"/>.</summary>
    public sealed class Appearance
    {
        public Color32 Uniform, Vest, Head, Pack, Gloves, Accent, Skin;
        public HeadStyle HeadStyle = HeadStyle.Helmet;
        public bool HasVest = true;
        public bool HasPack = true;

        public string Key =>
            $"{Uniform}{Vest}{Head}{Pack}{Gloves}{Accent}{Skin}{HeadStyle}{HasVest}{HasPack}";

        static Color32 C(byte r, byte g, byte b) => new Color32(r, g, b, 255);

        static readonly Color32[] Skins = { C(224, 186, 150), C(198, 150, 110), C(160, 112, 78), C(110, 76, 52), C(236, 204, 176) };
        static readonly Color32[] Hairs = { C(30, 24, 20), C(70, 48, 30), C(120, 90, 50), C(160, 150, 140), C(20, 20, 22) };

        /// <summary>Armed suspect: street clothes, sometimes a chest rig, often masked.</summary>
        public static Appearance RandomSuspect(System.Random r)
        {
            Color32[] tops = { C(52, 54, 50), C(70, 60, 48), C(46, 50, 60), C(78, 74, 70), C(60, 40, 38), C(40, 40, 42) };
            var a = new Appearance
            {
                Uniform = tops[r.Next(tops.Length)],
                Vest = C(64, 66, 48),
                Pack = C(36, 36, 36),
                Gloves = C(28, 28, 28),
                Accent = C(150, 50, 40),
                Skin = Skins[r.Next(Skins.Length)],
                HasVest = r.NextDouble() < 0.4,
                HasPack = false,
            };
            bool masked = r.NextDouble() < 0.6;
            a.HeadStyle = masked ? HeadStyle.Balaclava : HeadStyle.Hair;
            a.Head = masked ? C(26, 26, 28) : Hairs[r.Next(Hairs.Length)];
            return a;
        }

        /// <summary>Unarmed civilian: everyday clothes, no gear.</summary>
        public static Appearance RandomCivilian(System.Random r)
        {
            Color32[] tops = { C(150, 70, 60), C(70, 110, 150), C(180, 170, 140), C(90, 130, 90), C(200, 200, 196), C(120, 90, 140), C(170, 120, 60) };
            Color32 skin = Skins[r.Next(Skins.Length)];
            return new Appearance
            {
                Uniform = tops[r.Next(tops.Length)],
                Vest = C(0, 0, 0),
                Head = Hairs[r.Next(Hairs.Length)],
                Pack = C(0, 0, 0),
                Gloves = skin,
                Skin = skin,
                Accent = C(220, 190, 80),
                HeadStyle = HeadStyle.Hair,
                HasVest = false,
                HasPack = false,
            };
        }
    }

    /// <summary>A playable officer: look, role, passive ability and default kit.</summary>
    public sealed class OperatorDefinition
    {
        public string Callsign;
        public string FullName;
        public OperatorRole Role;
        public string RoleName;
        public string Ability;
        public float SpeedMultiplier = 1f;
        public float ArmorBonus = 0f;
        public float VisionMultiplier = 1f;
        public float ComplianceBonus = 0f;
        public float SpreadMultiplier = 1f;   // bloom per shot
        public float RecoveryMultiplier = 1f; // bloom recovery
        public bool AlwaysBreaches;
        public int ExtraTacticals;
        public float RegenPerSecond;          // medic
        public Appearance Look;
        public WeaponClass DefaultPrimary;
        public int DefaultSecondary;          // index into WeaponCatalog.Secondaries
        public ArmorType DefaultArmor = ArmorType.Medium;
        public TacticalType DefaultTactical = TacticalType.Flashbang;
    }

    public static class OperatorCatalog
    {
        static Color32 C(byte r, byte g, byte b) => new Color32(r, g, b, 255);
        static readonly Color32 PoliceBlue = new Color32(90, 140, 210, 255);

        public static readonly OperatorDefinition[] All =
        {
            new OperatorDefinition
            {
                Callsign = "KANE", FullName = "Sgt. Marcus Kane", Role = OperatorRole.Pointman, RoleName = "Ponta de lança",
                Ability = "+8% velocidade e recupera a pontaria mais depressa. Entra primeiro.",
                SpeedMultiplier = 1.08f, RecoveryMultiplier = 1.3f,
                DefaultPrimary = WeaponClass.SMG, DefaultSecondary = 0, DefaultArmor = ArmorType.Light,
                Look = new Appearance { Uniform = C(38, 46, 64), Vest = C(30, 34, 44), Head = C(34, 38, 48), Pack = C(26, 30, 38),
                                        Gloves = C(24, 24, 26), Accent = PoliceBlue, Skin = C(198, 150, 110) },
            },
            new OperatorDefinition
            {
                Callsign = "RIVERA", FullName = "Cpl. Ana Rivera", Role = OperatorRole.Breacher, RoleName = "Arrombadora",
                Ability = "Arromba portas trancadas à primeira e atordoa quem estiver atrás. +1 granada tática.",
                AlwaysBreaches = true, ExtraTacticals = 1,
                DefaultPrimary = WeaponClass.Shotgun, DefaultSecondary = 0, DefaultArmor = ArmorType.Medium,
                Look = new Appearance { Uniform = C(46, 50, 58), Vest = C(96, 88, 66), Head = C(40, 44, 50), Pack = C(70, 66, 50),
                                        Gloves = C(30, 28, 24), Accent = PoliceBlue, Skin = C(160, 112, 78) },
            },
            new OperatorDefinition
            {
                Callsign = "OKAFOR", FullName = "Off. Daniel Okafor", Role = OperatorRole.Heavy, RoleName = "Pesado",
                Ability = "+25 de colete extra. Mais lento, mas aguenta muito mais dano.",
                ArmorBonus = 25f, SpeedMultiplier = 0.94f,
                DefaultPrimary = WeaponClass.LMG, DefaultSecondary = 1, DefaultArmor = ArmorType.Heavy,
                Look = new Appearance { Uniform = C(30, 32, 36), Vest = C(22, 24, 26), Head = C(26, 28, 30), Pack = C(20, 22, 24),
                                        Gloves = C(18, 18, 20), Accent = PoliceBlue, Skin = C(110, 76, 52) },
            },
            new OperatorDefinition
            {
                Callsign = "LINDQVIST", FullName = "Insp. Erik Lindqvist", Role = OperatorRole.Negotiator, RoleName = "Negociador",
                Ability = "Suspeitos e civis rendem-se com muito mais facilidade quando ele grita.",
                ComplianceBonus = 0.2f,
                DefaultPrimary = WeaponClass.AssaultRifle, DefaultSecondary = 2, DefaultArmor = ArmorType.Medium,
                Look = new Appearance { Uniform = C(44, 52, 70), Vest = C(50, 58, 76), Head = C(30, 36, 56), Pack = C(34, 40, 54),
                                        Gloves = C(26, 26, 30), Accent = PoliceBlue, Skin = C(236, 204, 176), HeadStyle = HeadStyle.Cap, HasPack = false },
            },
            new OperatorDefinition
            {
                Callsign = "TANAKA", FullName = "Off. Yuki Tanaka", Role = OperatorRole.Marksman, RoleName = "Atiradora",
                Ability = "Vê 15% mais longe e o disparo dispersa 30% menos.",
                VisionMultiplier = 1.15f, SpreadMultiplier = 0.7f,
                DefaultPrimary = WeaponClass.Sniper, DefaultSecondary = 0, DefaultArmor = ArmorType.Light,
                Look = new Appearance { Uniform = C(58, 62, 66), Vest = C(48, 52, 56), Head = C(52, 56, 60), Pack = C(40, 44, 48),
                                        Gloves = C(26, 26, 28), Accent = PoliceBlue, Skin = C(224, 186, 150) },
            },
            new OperatorDefinition
            {
                Callsign = "MOREAU", FullName = "Off. Claire Moreau", Role = OperatorRole.Medic, RoleName = "Médica",
                Ability = "Recupera vida lentamente e cura os colegas a menos de 4 m.",
                RegenPerSecond = 2f,
                DefaultPrimary = WeaponClass.AssaultRifle, DefaultSecondary = 2, DefaultArmor = ArmorType.Medium, DefaultTactical = TacticalType.Smoke,
                Look = new Appearance { Uniform = C(40, 48, 62), Vest = C(44, 52, 66), Head = C(38, 44, 58), Pack = C(150, 40, 40),
                                        Gloves = C(220, 220, 220), Accent = C(200, 50, 50), Skin = C(236, 204, 176) },
            },
        };
    }

    /// <summary>What an officer deploys with.</summary>
    public sealed class Loadout
    {
        public OperatorDefinition Operator;
        public WeaponStats Primary;
        public WeaponStats Secondary;
        public ArmorType Armor;
        public TacticalType Tactical;

        public static Loadout Default(OperatorDefinition op) => new Loadout
        {
            Operator = op,
            Primary = WeaponCatalog.Primary(op.DefaultPrimary),
            Secondary = WeaponCatalog.Secondaries[op.DefaultSecondary],
            Armor = op.DefaultArmor,
            Tactical = op.DefaultTactical,
        };

        public static float ArmorValue(ArmorType a) => a == ArmorType.Light ? 25f : a == ArmorType.Heavy ? 100f : 50f;
        public static float ArmorSpeed(ArmorType a) => a == ArmorType.Light ? 1.06f : a == ArmorType.Heavy ? 0.9f : 1f;
        public static string ArmorName(ArmorType a) => a == ArmorType.Light ? "Ligeiro" : a == ArmorType.Heavy ? "Pesado" : "Médio";
        public static string TacticalName(TacticalType t) => t == TacticalType.Flashbang ? "Flashbang" : "Fumo";
        public int TacticalCount => 3 + (Operator != null ? Operator.ExtraTacticals : 0);
    }
}
