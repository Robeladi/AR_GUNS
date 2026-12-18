namespace ARGuns
{
    public enum WeaponType : byte { Pistol = 0, Assault = 1, Sniper = 2 }

    public sealed class WeaponData
    {
        public string Name;
        public int Damage;
        public float HeadMultiplier;
        public float Rpm;
        public bool Automatic;
        public int MagSize;
        public float ReloadTime;
        public float Range;
        public float FalloffStart;
        public float MinDamageFactor;
        public float HipSpread;   // gradi
        public float AdsSpread;   // gradi
        public bool HasScope;
        public float Recoil;      // ampiezza del rinculo visivo del mirino

        public float FireInterval => 60f / Rpm;

        public static readonly WeaponData[] Catalog =
        {
            new WeaponData { Name = "Pistola", Damage = 26, HeadMultiplier = 2f, Rpm = 360, Automatic = false,
                MagSize = 12, ReloadTime = 1.4f, Range = 40, FalloffStart = 15, MinDamageFactor = 0.6f,
                HipSpread = 1.2f, AdsSpread = 0.5f, HasScope = false, Recoil = 18 },
            new WeaponData { Name = "Fucile d'assalto", Damage = 20, HeadMultiplier = 1.75f, Rpm = 600, Automatic = true,
                MagSize = 30, ReloadTime = 2.2f, Range = 60, FalloffStart = 25, MinDamageFactor = 0.65f,
                HipSpread = 2.5f, AdsSpread = 0.8f, HasScope = false, Recoil = 10 },
            new WeaponData { Name = "Cecchino", Damage = 95, HeadMultiplier = 2f, Rpm = 45, Automatic = false,
                MagSize = 5, ReloadTime = 3.0f, Range = 150, FalloffStart = 150, MinDamageFactor = 1f,
                HipSpread = 6f, AdsSpread = 0.05f, HasScope = true, Recoil = 40 },
        };

        public static WeaponData Get(WeaponType t) => Catalog[(int)t];
    }

    public enum GrenadeType : byte { Explosive = 0, Flash = 1 }

    public sealed class GrenadeData
    {
        public string Name;
        public float Fuse;
        public float Radius;
        public int MaxDamage;        // solo esplosiva
        public float MaxBlindTime;   // solo accecante, secondi a piena intensità
        public int PerLife;

        public static readonly GrenadeData[] Catalog =
        {
            new GrenadeData { Name = "Esplosiva", Fuse = 2.5f, Radius = 4.5f, MaxDamage = 110, PerLife = 1 },
            new GrenadeData { Name = "Accecante", Fuse = 1.8f, Radius = 9f, MaxBlindTime = 3f, PerLife = 1 },
        };

        public static GrenadeData Get(GrenadeType t) => Catalog[(int)t];

        public const float ThrowSpeed = 7f;
        public const float ThrowUpBias = 0.35f;
    }
}
