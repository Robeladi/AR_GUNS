namespace ARGuns
{
    /// <summary>Costanti di gioco. Tutte le distanze sono in metri (spazio condiviso).</summary>
    public static class GameConfig
    {
        public const int MaxHealth = 100;
        public const float RespawnDelay = 15f;
        public const float RegenDelay = 5f;      // secondi senza essere colpiti prima che la vita si rigeneri
        public const float RegenPerSecond = MaxHealth / 3f;      // vita piena in 3 secondi
        public const float SpawnProtection = 10f; // scudo all'ingresso in partita e a ogni rinascita: nessun danno
        public const int KillsToWin = 10;
        public const int MaxPlayers = 6;      // massimo assoluto (3v3); il limite reale dipende dalla modalità

        public const ushort GamePort = 7777;
        public const int DiscoveryPort = 47777;
        public const string DiscoveryTag = "ARGUNS1";

        // Hitbox stimate a partire dalla posa del telefono (il telefono è tenuto davanti al viso).
        public const float PhoneToHeadBack = 0.40f;   // distanza telefono -> centro testa, all'indietro
        public const float HeadRadius = 0.14f;
        public const float NeckDrop = 0.25f;          // dal centro testa all'inizio del busto
        public const float BodyRadius = 0.25f;
        public const float FootHeight = 0.25f;        // quota del fondo della capsula sopra il pavimento
        public const float AimTolerance = 0.05f;      // tolleranza base per errori di calibrazione
        public const float IdentifyMaxAngle = 35f;   // gradi: entro questo cono l'avversario visto dal riconoscimento è "lui"
    }
}
