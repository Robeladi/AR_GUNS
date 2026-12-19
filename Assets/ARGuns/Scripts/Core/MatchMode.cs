using UnityEngine;

namespace ARGuns
{
    /// <summary>Modalità multigiocatore scelta dall'host nella lobby.</summary>
    public enum MatchMode : byte { Duel = 0, FreeForAll3 = 1, Teams2v2 = 2, Teams3v3 = 3 }

    public static class MatchRules
    {
        public const byte NoTeam = 255;
        public const float MatchDuration = 600f; // 10 minuti

        public static readonly MatchMode[] All = { MatchMode.Duel, MatchMode.FreeForAll3, MatchMode.Teams2v2, MatchMode.Teams3v3 };

        public static int MaxPlayers(MatchMode m) => m switch
        {
            MatchMode.FreeForAll3 => 3,
            MatchMode.Teams2v2 => 4,
            MatchMode.Teams3v3 => 6,
            _ => 2,
        };

        public static bool IsTeams(MatchMode m) => m == MatchMode.Teams2v2 || m == MatchMode.Teams3v3;
        public static int TeamSize(MatchMode m) => MaxPlayers(m) / 2;

        public static string Name(MatchMode m) => m switch
        {
            MatchMode.FreeForAll3 => "1v1v1",
            MatchMode.Teams2v2 => "2v2",
            MatchMode.Teams3v3 => "3v3",
            _ => "1v1",
        };

        public static string TeamName(int team) => team == 0 ? "Blu" : "Rossi";
        public static Color TeamColor(int team) => team == 0 ? new Color(0.25f, 0.6f, 1f) : new Color(1f, 0.3f, 0.25f);
    }
}
