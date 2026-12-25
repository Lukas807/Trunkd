using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Trunkd
{
    /// <summary>
    /// Startmenü und Pause. Lässt sich mit beiden Tastaturhälften, jedem Gamepad und der Maus bedienen.
    /// Läuft nach dem RoundManager, damit ein Tastendruck im Menü nicht im selben Bild auch im Spiel zählt.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(PanelRenderer))]
    public sealed class GameMenu : MonoBehaviour
    {
        const string VolumeKey = "Volume";
        const int BulbsPerRow = 19;
        const long BlinkMilliseconds = 380;
        readonly (string name, float volume)[] volumeSteps = { ("AUS", 0f), ("LEISE", 0.3f), ("MITTEL", 0.6f), ("LAUT", 1f) };

        [SerializeField] RoundManager match;
        [SerializeField] PlayerInputHub input;
        [SerializeField] GameSounds sounds;

        PanelRenderer panel;
        VisualElement root;
        VisualElement title;
        VisualElement help;
        Label heading;
        Label[] rows;
        Action[] actions = Array.Empty<Action>();
        int selected;
        int volumeStep;
        bool wasOpen;
        /// <summary>Hat Start gerade die Revanche ausgelöst oder die Treffer-Szene übersprungen, darf er nicht auch noch pausieren.</summary>
        RoundPhase lastPhase;

        public bool IsOpen => match.Phase == RoundPhase.Menu || match.IsPaused;
        public VisualElement Root => root;

        void Awake()
        {
            volumeStep = Mathf.Clamp(PlayerPrefs.GetInt(VolumeKey, volumeSteps.Length - 1), 0, volumeSteps.Length - 1);
            AudioListener.volume = volumeSteps[volumeStep].volume;
        }

        void OnEnable()
        {
            panel = GetComponent<PanelRenderer>();
            panel.RegisterUIReloadCallback(OnReload);
        }

        void OnDisable() => panel.UnregisterUIReloadCallback(OnReload);

        void OnReload(PanelRenderer _, VisualElement newRoot, int version)
        {
            root = newRoot.Q("menu");
            title = root.Q("title");
            help = root.Q("help");
            heading = root.Q<Label>("heading");
            rows = root.Query<Label>(className: "menu__row").ToList().ToArray();
            for (int i = 0; i < rows.Length; i++)
            {
                int row = i;
                rows[i].RegisterCallback<PointerEnterEvent>(_ => Select(row));
                rows[i].RegisterCallback<ClickEvent>(_ => Run(row));
            }
            root.Query(className: "sign__bulbs").ForEach(AddBulbs);
            wasOpen = false;
        }

        static void AddBulbs(VisualElement row)
        {
            row.Clear();
            for (int i = 0; i < BulbsPerRow; i++)
            {
                var bulb = new VisualElement();
                bulb.AddToClassList("sign__bulb");
                bulb.EnableInClassList("sign__bulb--on", i % 2 == 0);
                row.Add(bulb);
            }
            row.schedule.Execute(() =>
            {
                foreach (VisualElement bulb in row.Children()) bulb.ToggleInClassList("sign__bulb--on");
            }).Every(BlinkMilliseconds);
        }

        void Update()
        {
            if (root == null) return;

            if (match.IsPaused && input.PausePressed) match.SetPaused(false);
            else if (match.CanPause && match.Phase == lastPhase && input.PausePressed) match.SetPaused(true);
            else if (IsOpen && wasOpen)
            {
                if (input.MenuStep != 0) Select((selected + input.MenuStep + actions.Length) % actions.Length);
                if (input.ConfirmPressed) Run(selected);
            }

            if (IsOpen != wasOpen) Refresh();
            lastPhase = match.Phase;
        }

        void Refresh()
        {
            wasOpen = IsOpen;
            root.EnableInClassList("hidden", !IsOpen);
            UnityEngine.Cursor.visible = IsOpen;
            if (!IsOpen) return;

            bool isMain = match.Phase == RoundPhase.Menu;
            title.EnableInClassList("hidden", !isMain);
            help.EnableInClassList("hidden", !isMain);
            heading.EnableInClassList("hidden", isMain);
            actions = isMain
                ? new Action[] { StartGame, NextVolume, Quit }
                : new Action[] { Resume, NextVolume, BackToMenu };
            rows[0].text = isMain ? "SPIELEN" : "WEITER";
            rows[2].text = isMain ? "BEENDEN" : "HAUPTMENÜ";
            ShowVolume();
            selected = 0;
            ShowSelection();
        }

        void Select(int row)
        {
            if (row == selected) return;
            selected = row;
            sounds.Play(Sfx.Thump, 0.4f, 1.5f);
            ShowSelection();
        }

        void ShowSelection()
        {
            for (int i = 0; i < rows.Length; i++) rows[i].EnableInClassList("menu__row--selected", i == selected);
        }

        void Run(int row)
        {
            sounds.Play(Sfx.Pop, 0.7f);
            actions[row]();
            if (IsOpen != wasOpen || match.Phase == RoundPhase.Menu) Refresh();
            Select(row);
        }

        void StartGame() => match.StartMatch();
        void Resume() => match.SetPaused(false);

        void BackToMenu()
        {
            match.SetPaused(false);
            match.OpenMenu();
        }

        void NextVolume()
        {
            volumeStep = (volumeStep + 1) % volumeSteps.Length;
            AudioListener.volume = volumeSteps[volumeStep].volume;
            PlayerPrefs.SetInt(VolumeKey, volumeStep);
            ShowVolume();
        }

        void ShowVolume() => rows[1].text = $"TON: {volumeSteps[volumeStep].name}";

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
