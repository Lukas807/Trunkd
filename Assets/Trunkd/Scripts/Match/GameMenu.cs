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
        enum Page { Main, Maps, Online, Join, Waiting, Pause }

        const string VolumeKey = "Volume";
        readonly (string name, float volume)[] volumeSteps = { ("AUS", 0f), ("LEISE", 0.3f), ("MITTEL", 0.6f), ("LAUT", 1f) };

        [SerializeField] RoundManager match;
        [SerializeField] PlayerInputHub input;
        [SerializeField] GameSounds sounds;
        [SerializeField] OnlineSession online;
        [SerializeField] MenuStage stage;

        PanelRenderer panel;
        VisualElement root;
        VisualElement title;
        VisualElement help;
        VisualElement sign;
        Label signTitle;
        Label signTagline;
        Label heading;
        Label status;
        Label code;
        TextField codeField;
        Page page;
        /// <summary>Die Spielfeldauswahl führt danach zum Online-Spiel statt zum gemeinsamen PC.</summary>
        bool choosesForOnline;
        Label[] rows;
        (string text, Action run)[] entries = Array.Empty<(string, Action)>();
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
            sign = root.Q("sign");
            signTitle = root.Q<Label>("sign-title");
            signTagline = root.Q<Label>("sign-tagline");
            heading = root.Q<Label>("heading");
            status = root.Q<Label>("status");
            code = root.Q<Label>("code");
            codeField = root.Q<TextField>("code-field");
            codeField.RegisterValueChangedCallback(change => codeField.SetValueWithoutNotify(CleanCode(change.newValue)));
            rows = root.Query<Label>(className: "menu__row").ToList().ToArray();
            for (int i = 0; i < rows.Length; i++)
            {
                int row = i;
                rows[i].RegisterCallback<PointerEnterEvent>(_ => Select(row));
                rows[i].RegisterCallback<ClickEvent>(_ => Run(row));
            }
            wasOpen = false;
        }

        static string CleanCode(string typed) =>
            new string(Array.FindAll(typed.ToUpperInvariant().ToCharArray(), char.IsLetterOrDigit));

        void Update()
        {
            if (root == null) return;

            if (IsOpen && wasOpen) FollowConnection();
            if (match.IsPaused && input.PausePressed) match.SetPaused(false);
            else if (match.CanPause && match.Phase == lastPhase && input.PausePressed) match.SetPaused(true);
            else if (IsOpen && wasOpen) Navigate();

            bool leftPause = IsOpen && page == Page.Pause != match.IsPaused;
            if (IsOpen != wasOpen || leftPause) Refresh();
            lastPhase = match.Phase;
        }

        /// <summary>Wechselt die Seite, wenn sich an der Online-Verbindung etwas getan hat.</summary>
        void FollowConnection()
        {
            if (page == Page.Pause) return;
            bool busy = online.Status != OnlineStatus.Offline;
            if (busy && page != Page.Waiting) Show(Page.Waiting);
            else if (!busy && page == Page.Waiting) Show(Page.Online);
            else if (page == Page.Waiting) ShowWaiting();
        }

        void Navigate()
        {
            if (page == Page.Join)
            {
                // W, S und Leertaste gehören hier zum Textfeld.
                if (input.PausePressed) Show(Page.Online);
                else if (input.SubmitPressed) Run(0);
                return;
            }
            if (page == Page.Maps && input.PausePressed)
            {
                LeaveMaps();
                return;
            }
            if (input.MenuStep != 0) Select((selected + input.MenuStep + entries.Length) % entries.Length);
            if (input.ConfirmPressed) Run(selected);
        }

        void Refresh()
        {
            wasOpen = IsOpen;
            root.EnableInClassList("hidden", !IsOpen);
            UnityEngine.Cursor.visible = IsOpen;
            if (!IsOpen)
            {
                stage.Show(false);
                return;
            }

            if (match.IsPaused) Show(Page.Pause);
            else Show(online.Message == "" ? Page.Main : Page.Online);
        }

        void Show(Page next)
        {
            page = next;
            bool isMain = page == Page.Main;
            bool isMaps = page == Page.Maps;
            root.EnableInClassList("menu--maps", isMaps);
            // Bei Pause und Spielfeldauswahl bleibt das Spielfeld zu sehen.
            bool onStage = page != Page.Pause && !isMaps;
            stage.Show(onStage);
            root.EnableInClassList("menu--stage", onStage);
            ShowIf(sign, isMaps);
            ShowIf(title, page != Page.Pause && !isMaps);
            ShowIf(help, isMain);
            ShowIf(heading, page == Page.Pause || isMaps);
            heading.text = isMaps ? "SPIELFELD" : "PAUSE";
            ShowIf(status, page is Page.Online or Page.Join or Page.Waiting);
            ShowIf(codeField, page == Page.Join);
            ShowIf(code, false);
            entries = page switch
            {
                Page.Main => new (string, Action)[]
                {
                    ("ZU ZWEIT AN EINEM PC", () => ShowMaps(false)), ("ONLINE SPIELEN", () => Show(Page.Online)), (VolumeText, NextVolume), ("BEENDEN", Quit)
                },
                Page.Maps => MapEntries(),
                Page.Online => new (string, Action)[]
                {
                    ("SPIEL ERSTELLEN", () => ShowMaps(true)), ("MIT CODE BEITRETEN", () => Show(Page.Join)), ("ZURÜCK", () => Show(Page.Main))
                },
                Page.Join => new (string, Action)[] { ("BEITRETEN", Join), ("ZURÜCK", () => Show(Page.Online)) },
                Page.Waiting => new (string, Action)[] { ("ABBRECHEN", online.Leave) },
                _ => new (string, Action)[]
                {
                    ("WEITER", Resume), (VolumeText, NextVolume), (match.IsOnline ? "SPIEL VERLASSEN" : "HAUPTMENÜ", BackToMenu)
                }
            };
            if (page == Page.Online) status.text = online.Message == "" ? "Jeder spielt an seinem eigenen PC" : online.Message;
            if (page == Page.Join)
            {
                status.text = "Code von deinem Mitspieler eingeben";
                codeField.SetValueWithoutNotify("");
                codeField.schedule.Execute(() => codeField.Focus()).StartingIn(50);
            }
            else codeField.Blur();
            selected = isMaps ? match.MapChoice : 0;
            ShowRows();
            if (page == Page.Waiting) ShowWaiting();
        }

        void ShowMaps(bool forOnline)
        {
            choosesForOnline = forOnline;
            Show(Page.Maps);
        }

        void LeaveMaps() => Show(choosesForOnline ? Page.Online : Page.Main);

        /// <summary>Alle Spielfelder, dann "jede Runde anders", dann zurück.</summary>
        (string, Action)[] MapEntries()
        {
            int count = match.Maps.Count;
            var list = new (string, Action)[count + 2];
            for (int i = 0; i <= count; i++)
            {
                int choice = i;
                list[i] = (i < count ? match.Maps.All[i].title.ToUpperInvariant() : "JEDE RUNDE ANDERS", () => PlayOn(choice));
            }
            list[count + 1] = ("ZURÜCK", LeaveMaps);
            return list;
        }

        void PlayOn(int choice)
        {
            match.ChooseMap(choice);
            if (choosesForOnline) online.CreateGame();
            else match.StartMatch();
        }

        void ShowWaiting()
        {
            bool hasCode = online.Status == OnlineStatus.WaitingForGuest;
            status.text = hasCode ? "Schick deinem Mitspieler diesen Code" : "Verbinde ...";
            code.text = online.Code;
            ShowIf(code, hasCode);
            if (!hasCode || entries.Length > 1) return;
            entries = new (string, Action)[] { ("CODE KOPIEREN", CopyCode), ("ABBRECHEN", online.Leave) };
            ShowRows();
        }

        void CopyCode()
        {
            GUIUtility.systemCopyBuffer = online.Code;
            entries[0].text = "KOPIERT!";
            ShowRows();
        }

        void Join()
        {
            string typed = CleanCode(codeField.value);
            if (typed.Length > 0) online.JoinGame(typed);
        }

        static void ShowIf(VisualElement element, bool visible) => element.EnableInClassList("hidden", !visible);

        void Select(int row)
        {
            if (row == selected) return;
            selected = row;
            sounds.Play(Sfx.Select, 0.6f);
            ShowRows();
        }

        void ShowRows()
        {
            if (page == Page.Maps)
            {
                if (selected <= match.Maps.Count) match.ChooseMap(selected);
                signTitle.text = match.ChangesMapEveryRound ? "Jede Runde anders" : match.Maps.Current.title;
                signTagline.text = match.ChangesMapEveryRound ? "Alle Spielfelder der Reihe nach." : match.Maps.Current.tagline;
            }
            for (int i = 0; i < rows.Length; i++)
            {
                ShowIf(rows[i], i < entries.Length);
                if (i >= entries.Length) continue;
                rows[i].text = entries[i].text;
                rows[i].EnableInClassList("menu__row--selected", i == selected);
            }
        }

        void Run(int row)
        {
            selected = row;
            ShowRows();
            sounds.Play(Sfx.Confirm, 0.6f);
            entries[row].run();
        }

        void Resume() => match.SetPaused(false);

        void BackToMenu()
        {
            if (match.IsOnline)
            {
                online.Leave();
                return;
            }
            match.SetPaused(false);
            match.OpenMenu();
        }

        void NextVolume()
        {
            volumeStep = (volumeStep + 1) % volumeSteps.Length;
            AudioListener.volume = volumeSteps[volumeStep].volume;
            PlayerPrefs.SetInt(VolumeKey, volumeStep);
            entries[selected].text = VolumeText;
            ShowRows();
        }

        string VolumeText => $"TON: {volumeSteps[volumeStep].name}";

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
