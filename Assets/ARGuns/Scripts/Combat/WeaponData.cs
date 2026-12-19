namespace ARGuns
{
    public enum WeaponType : byte { Pistol = 0, Smg = 1, Shotgun = 2, Assault = 3, Lmg = 4, Marksman = 5 }

    /// <summary>Ottica usata mirando. None = solo un leggero ingrandimento con il mirino normale.</summary>
    public enum SightType : byte { None = 0, RedDot = 1, Acog = 2 }

    /// <summary>Forma del mirino a fianco (hip fire).</summary>
    public enum CrosshairStyle : byte { Cross = 0, Circle = 1, Dot = 2 }

    public sealed class WeaponData
    {
        public string Name;
        public string ShortName;      // per i pulsanti dell'HUD
        public bool Secondary;        // la pistola; le altre sono armi principali
        public int Damage;            // per colpo al corpo (per il pompa: 8 pallini da 12 = 96 a bruciapelo)
        public float HeadMultiplier;
        public float Rpm;
        public bool Automatic;
        public int MagSize;           // munizioni infinite: si ricarica sempre il caricatore pieno
        public float ReloadTime;
        public float DrawTime;        // tempo per estrarre l'arma
        public float AdsTime;         // tempo per portare l'arma in mira
        public float Range;           // oltre questa distanza il colpo non conta
        public float FalloffStart;    // fine della distanza ideale: fin qui danno pieno
        public float FalloffEnd;      // da qui in poi il danno resta al minimo
        public float MinDamageFactor; // fattore di danno minimo (60%)
        public bool Collapses;        // pompa: oltre FalloffEnd il danno crolla fino alla portata massima
        public int Pellets = 1;       // pallini (solo effetto visivo, il danno è già nel totale)
        public float HipSpread;       // gradi, da fermo
        public float AdsSpread;       // gradi, da fermo e mirando
        public float BloomPerShot;    // gradi aggiunti a ogni colpo
        public float BloomMax;        // gradi massimi di allargamento per la raffica
        public float BloomRecovery;   // gradi al secondo di recupero
        public float MoveSpread;      // gradi in più per ogni m/s di movimento
        public float AdsZoom;         // ingrandimento mirando
        public SightType Sight;
        public CrosshairStyle Crosshair;
        public float Recoil;          // ampiezza del rinculo visivo
        public float Control;         // 0..1, solo per la scheda dell'equipaggiamento (alto = rinculo facile)
        public string Role;           // descrizione breve per la scheda

        public float FireInterval => 60f / Rpm;

        public static readonly WeaponData[] Catalog =
        {
            new WeaponData { Name = "Pistola", ShortName = "Pistola", Secondary = true,
                Damage = 25, HeadMultiplier = 2f, Rpm = 360, Automatic = false, MagSize = 12, ReloadTime = 1.4f,
                DrawTime = 0.35f, AdsTime = 0.15f, Range = 40, FalloffStart = 8, FalloffEnd = 20, MinDamageFactor = 0.6f,
                HipSpread = 1.2f, AdsSpread = 0.5f, BloomPerShot = 0.6f, BloomMax = 3f, BloomRecovery = 6f, MoveSpread = 0.8f,
                AdsZoom = 1.2f, Sight = SightType.None, Crosshair = CrosshairStyle.Cross, Recoil = 18, Control = 0.7f, Role = "Secondaria, sempre con te" },
            // Fortissima da vicino (0-5 m), poi il danno cala fino al 60%.
            new WeaponData { Name = "Mitraglietta", ShortName = "SMG",
                Damage = 18, HeadMultiplier = 2f, Rpm = 900, Automatic = true, MagSize = 32, ReloadTime = 1.8f,
                DrawTime = 0.35f, AdsTime = 0.15f, Range = 30, FalloffStart = 5, FalloffEnd = 15, MinDamageFactor = 0.6f,
                HipSpread = 2.0f, AdsSpread = 1.2f, BloomPerShot = 0.25f, BloomMax = 3f, BloomRecovery = 8f, MoveSpread = 0.4f,
                AdsZoom = 1.2f, Sight = SightType.None, Crosshair = CrosshairStyle.Cross, Recoil = 8, Control = 0.75f, Role = "Velocissima da vicino (0-5 m)" },
            // 1-2 colpi entro 3 m, quasi inutile oltre gli 8, ricarica lenta.
            new WeaponData { Name = "Fucile a pompa", ShortName = "Pompa",
                Damage = 96, HeadMultiplier = 2f, Rpm = 70, Automatic = false, MagSize = 6, ReloadTime = 3.4f,
                DrawTime = 0.5f, AdsTime = 0.2f, Range = 12, FalloffStart = 3, FalloffEnd = 8, MinDamageFactor = 0.6f, Collapses = true, Pellets = 8,
                HipSpread = 5f, AdsSpread = 4f, BloomPerShot = 0f, BloomMax = 0f, BloomRecovery = 10f, MoveSpread = 0.3f,
                AdsZoom = 1.2f, Sight = SightType.None, Crosshair = CrosshairStyle.Circle, Recoil = 35, Control = 0.4f, Role = "1-2 colpi entro 3 m, inutile oltre 8 m" },
            new WeaponData { Name = "Fucile d'assalto", ShortName = "Assalto",
                Damage = 25, HeadMultiplier = 2f, Rpm = 650, Automatic = true, MagSize = 30, ReloadTime = 2.2f,
                DrawTime = 0.5f, AdsTime = 0.25f, Range = 60, FalloffStart = 12, FalloffEnd = 30, MinDamageFactor = 0.6f,
                HipSpread = 2.2f, AdsSpread = 0.6f, BloomPerShot = 0.3f, BloomMax = 4f, BloomRecovery = 7f, MoveSpread = 0.6f,
                AdsZoom = 1.5f, Sight = SightType.RedDot, Crosshair = CrosshairStyle.Cross, Recoil = 10, Control = 0.7f, Role = "Versatile, rinculo prevedibile (3-12 m)" },
            // Caricatore enorme, lenta da impugnare e ricaricare, imprecisa in movimento.
            new WeaponData { Name = "Mitragliatrice leggera", ShortName = "LMG",
                Damage = 22, HeadMultiplier = 2f, Rpm = 600, Automatic = true, MagSize = 100, ReloadTime = 5.0f,
                DrawTime = 1.1f, AdsTime = 0.45f, Range = 60, FalloffStart = 12, FalloffEnd = 30, MinDamageFactor = 0.6f,
                HipSpread = 3.5f, AdsSpread = 0.9f, BloomPerShot = 0.25f, BloomMax = 5f, BloomRecovery = 5f, MoveSpread = 2.5f,
                AdsZoom = 1.5f, Sight = SightType.RedDot, Crosshair = CrosshairStyle.Cross, Recoil = 12, Control = 0.45f, Role = "100 colpi, lenta e caotica (3-12 m)" },
            // DMR + cecchino: semiautomatico, circa 1 colpo al secondo. Testa = eliminazione, corpo = 2 colpi.
            // Senza ottica è poco preciso.
            new WeaponData { Name = "Fucile di precisione", ShortName = "Precisione",
                Damage = 55, HeadMultiplier = 2.5f, Rpm = 65, Automatic = false, MagSize = 10, ReloadTime = 2.6f,
                DrawTime = 0.6f, AdsTime = 0.35f, Range = 120, FalloffStart = 15, FalloffEnd = 50, MinDamageFactor = 0.6f,
                HipSpread = 4f, AdsSpread = 0.1f, BloomPerShot = 1.5f, BloomMax = 3f, BloomRecovery = 3f, MoveSpread = 1.5f,
                AdsZoom = 2.5f, Sight = SightType.Acog, Crosshair = CrosshairStyle.Dot, Recoil = 30, Control = 0.35f, Role = "Testa = eliminazione, 2 colpi al corpo (8-15 m)" },
        };

        public static int Count => Catalog.Length;
        public static WeaponData Get(WeaponType t) => Catalog[(int)t];

        /// <summary>
        /// Danno a una certa distanza: pieno nella distanza ideale, poi cala fino al 60% (a FalloffEnd) e resta lì.
        /// Il pompa invece oltre FalloffEnd crolla quasi a zero. 0 oltre la portata.
        /// </summary>
        public float DamageFactorAt(float dist)
        {
            if (dist > Range) return 0f;
            if (dist <= FalloffStart) return 1f;
            if (dist <= FalloffEnd)
                return UnityEngine.Mathf.Lerp(1f, MinDamageFactor, UnityEngine.Mathf.InverseLerp(FalloffStart, FalloffEnd, dist));
            return Collapses ? UnityEngine.Mathf.Lerp(MinDamageFactor, 0.1f, UnityEngine.Mathf.InverseLerp(FalloffEnd, Range, dist)) : MinDamageFactor;
        }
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
            new GrenadeData { Name = "Esplosiva", Fuse = 2.5f, Radius = 4f, MaxDamage = 100, PerLife = 1 },   // 100 al centro, 0 a 4 m
            new GrenadeData { Name = "Accecante", Fuse = 1.8f, Radius = 9f, MaxBlindTime = 3f, PerLife = 1 },  // fino a 3 s se la guardi
            // PerLife: 1 per tipo, si riprendono solo alla rinascita. Le proprie granate feriscono/accecano anche chi le lancia.
        };

        public static GrenadeData Get(GrenadeType t) => Catalog[(int)t];

        public const float ThrowSpeed = 7f;
        public const float ThrowUpBias = 0.35f;
    }
}
