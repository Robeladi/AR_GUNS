using UnityEngine;
using UnityEngine.UI;

namespace ARGuns
{
    /// <summary>
    /// Menu del singleplayer: sfide del poligono (con record e medaglie per l'arma principale scelta),
    /// ondate di droni con la difficoltà, e lo spazio in cui giochi (stanza, normale, all'aperto).
    /// </summary>
    public class SoloMenu
    {
        readonly RectTransform panel;
        readonly Text[] rangeBest = new Text[4];
        readonly Text[] droneBest = new Text[3];
        readonly Text weaponNote;
        readonly Button spaceButton;
        static readonly RangeChallenge[] Challenges = { RangeChallenge.Classic, RangeChallenge.Reflex, RangeChallenge.Precision, RangeChallenge.Free };
        static readonly string[] ChallengeDesc =
        {
            "60 secondi, bersagli di tutti i tipi",
            "10 bersagli intorno a te: conta la velocità",
            "Bersagli piccoli e lontani, 60 secondi",
            "Senza tempo, per provare armi e rinculo",
        };
        static readonly SoloDifficulty[] Difficulties = { SoloDifficulty.Easy, SoloDifficulty.Normal, SoloDifficulty.Hard };

        public bool IsOpen => panel.gameObject.activeSelf;

        public SoloMenu(Transform root)
        {
            panel = UiFactory.Panel(root, "SoloMenu", Vector2.zero, Vector2.one, new Color(0.03f, 0.04f, 0.05f, 0.94f)).rectTransform;
            panel.GetComponent<Image>().raycastTarget = true;
            UiFactory.Label(panel, "Title", "DA SOLO", 56, TextAnchor.MiddleCenter, new Vector2(0, 0.88f), new Vector2(1, 0.98f));

            // Poligono
            UiFactory.Label(panel, "RangeTitle", "Poligono", 40, TextAnchor.MiddleLeft, new Vector2(0.04f, 0.79f), new Vector2(0.5f, 0.87f));
            weaponNote = UiFactory.Label(panel, "WeaponNote", "", 24, TextAnchor.MiddleLeft, new Vector2(0.04f, 0.74f), new Vector2(0.5f, 0.79f));
            for (int i = 0; i < Challenges.Length; i++)
            {
                var c = Challenges[i];
                float y1 = 0.73f - i * 0.14f;
                UiFactory.Button(panel, "R" + i, SoloGame.ChallengeName(c), new Vector2(0.04f, y1 - 0.11f), new Vector2(0.2f, y1),
                    () => { Close(); SoloGame.Instance?.StartRange(c); }, fontSize: 32);
                UiFactory.Label(panel, "RD" + i, ChallengeDesc[i], 24, TextAnchor.UpperLeft, new Vector2(0.21f, y1 - 0.055f), new Vector2(0.5f, y1));
                rangeBest[i] = UiFactory.Label(panel, "RB" + i, "", 24, TextAnchor.UpperLeft, new Vector2(0.21f, y1 - 0.11f), new Vector2(0.5f, y1 - 0.055f));
                rangeBest[i].color = new Color(1f, 0.8f, 0.3f);
            }

            // Droni
            UiFactory.Label(panel, "DroneTitle", "Ondate di droni", 40, TextAnchor.MiddleLeft, new Vector2(0.54f, 0.79f), new Vector2(0.96f, 0.87f));
            UiFactory.Label(panel, "DroneNote", "Kamikaze, corazzati, cecchini e un boss ogni 5 ondate", 24, TextAnchor.MiddleLeft, new Vector2(0.54f, 0.74f), new Vector2(0.96f, 0.79f));
            for (int i = 0; i < Difficulties.Length; i++)
            {
                var d = Difficulties[i];
                float y1 = 0.73f - i * 0.14f;
                UiFactory.Button(panel, "D" + i, SoloGame.DifficultyName(d), new Vector2(0.54f, y1 - 0.11f), new Vector2(0.7f, y1),
                    () => { Close(); SoloGame.Instance?.StartDrones(d); }, fontSize: 32);
                droneBest[i] = UiFactory.Label(panel, "DB" + i, "", 24, TextAnchor.MiddleLeft, new Vector2(0.71f, y1 - 0.11f), new Vector2(0.96f, y1));
                droneBest[i].color = new Color(1f, 0.8f, 0.3f);
            }

            // Spazio di gioco
            spaceButton = UiFactory.Button(panel, "Space", "", new Vector2(0.54f, 0.06f), new Vector2(0.78f, 0.16f), () =>
            {
                SoloGame.Space = (SoloSpace)(((int)SoloGame.Space + 1) % 3);
            }, fontSize: 28);
            UiFactory.Button(panel, "Close", "Chiudi", new Vector2(0.8f, 0.06f), new Vector2(0.96f, 0.16f), Close, fontSize: 34);
            panel.gameObject.SetActive(false);
        }

        public void Open()
        {
            panel.SetAsLastSibling();
            panel.gameObject.SetActive(true);
        }

        public void Close() => panel.gameObject.SetActive(false);

        public void Update()
        {
            if (!IsOpen) return;
            var w = Loadout.Chosen;
            weaponNote.text = $"Record con {WeaponData.Get(w).Name} (cambiala in Equipaggiamento)";
            for (int i = 0; i < Challenges.Length; i++)
            {
                string b = SoloGame.BestText(Challenges[i], w);
                rangeBest[i].text = b == "" ? "" : "Record: " + b;
            }
            for (int i = 0; i < Difficulties.Length; i++)
            {
                string b = SoloGame.BestDronesText(Difficulties[i]);
                droneBest[i].text = b == "" ? "" : "Record: " + b;
            }
            UiFactory.SetButtonLabel(spaceButton, "Spazio: " + SoloGame.SpaceName(SoloGame.Space));
        }
    }
}
