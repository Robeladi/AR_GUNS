using UnityEngine;

namespace ARGuns
{
    /// <summary>
    /// Equipaggiamento: un'arma principale a scelta fra 5, più pistola e 1 granata per tipo sempre incluse.
    /// La scelta è salvata sul telefono. Durante la partita vale dalla vita successiva.
    /// </summary>
    public static class Loadout
    {
        const string Key = "ARGuns.Primary";
        public static readonly WeaponType[] Primaries =
            { WeaponType.Smg, WeaponType.Shotgun, WeaponType.Assault, WeaponType.Lmg, WeaponType.Marksman };

        static bool loaded;
        static WeaponType chosen = WeaponType.Assault, active = WeaponType.Assault;

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            int v = PlayerPrefs.GetInt(Key, (int)WeaponType.Assault);
            chosen = v > 0 && v < WeaponData.Count ? (WeaponType)v : WeaponType.Assault;
            active = chosen;
        }

        /// <summary>Arma principale scelta (salvata).</summary>
        public static WeaponType Chosen { get { Load(); return chosen; } }

        /// <summary>Arma principale della vita in corso.</summary>
        public static WeaponType Active { get { Load(); return active; } }

        /// <summary>True se la scelta è diversa dall'arma che hai adesso (vale dalla prossima vita).</summary>
        public static bool Pending => Chosen != Active;

        public static void Choose(WeaponType t)
        {
            Load();
            if (t == WeaponType.Pistol) return;
            chosen = t;
            PlayerPrefs.SetInt(Key, (int)t);
            PlayerPrefs.Save();
            // Fuori dalla partita (o da morto) non c'è una vita in corso: vale subito al prossimo ingresso.
            var me = PlayerNet.Local;
            if (!me || !me.Alive.Value) active = t;
        }

        /// <summary>Chiamato a ogni (ri)nascita.</summary>
        public static void ApplyForNewLife() { Load(); active = chosen; }
    }
}
