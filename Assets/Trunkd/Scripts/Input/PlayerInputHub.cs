using UnityEngine;
using UnityEngine.InputSystem;

namespace Trunkd
{
    /// <summary>
    /// Liest Tastatur und Gamepads für alle Spieler an diesem PC und reicht Gas und Lenkung an die Autos weiter.
    /// Spieler 1 und 2 können immer die Tastatur nehmen, auch mit Gamepad. Spieler 3 und 4 brauchen eins.
    /// </summary>
    public sealed class PlayerInputHub : MonoBehaviour
    {
        [Tooltip("Reihenfolge: Spieler 1 (WASD), Spieler 2 (Pfeiltasten), Spieler 3 und 4 (Gamepad).")]
        [SerializeField] CarController[] cars;

        GamepadSeats seats = new GamepadSeats(2);
        PlayerActions[] players;
        InputAction confirm;
        InputAction submit;
        InputAction skip;
        InputAction pause;
        InputAction menuUp;
        InputAction menuDown;
        InputAction[] buttons;
        readonly Buzz[] buzzes = new Buzz[PlayerSet.Max];

        public int GamepadCount => Gamepad.all.Count;

        /// <summary>Aus = alle Autos bekommen weder Gas noch Lenkung, z. B. im Countdown.</summary>
        public bool DrivingEnabled { get; set; } = true;

        /// <summary>Online: Beide Tastenhälften und alle Gamepads steuern dasselbe Auto, die Eingaben verteilt OnlineMatch.</summary>
        public bool IsOnline { get; set; }
        /// <summary>Online: Nummer des eigenen Autos.</summary>
        public int OnlinePlayer { get; set; }

        public DriveInput ReadAnyone()
        {
            if (!DrivingEnabled) return default;
            float throttle = 0f, steer = 0f;
            bool boost = false;
            foreach (PlayerActions player in players)
            {
                throttle += player.Throttle.ReadValue<float>();
                steer += player.Steer.ReadValue<float>();
                boost |= player.Boost.IsPressed();
            }
            return new DriveInput(throttle, steer, boost);
        }

        /// <summary>Enter, Leertaste oder Start/A auf einem beliebigen Gamepad.</summary>
        public bool ConfirmPressed => confirm.WasPressedThisFrame();

        /// <summary>Nur Enter oder A, weil die Leertaste in ein Textfeld gehört.</summary>
        public bool SubmitPressed => submit.WasPressedThisFrame();

        /// <summary>Wie Bestätigen, aber ohne A und Leertaste: Damit fährt man gerade und würde versehentlich überspringen.</summary>
        public bool SkipPressed => skip.WasPressedThisFrame();

        /// <summary>Escape oder Start auf einem beliebigen Gamepad.</summary>
        public bool PausePressed => pause.WasPressedThisFrame();

        /// <summary>-1 = eine Zeile hoch, 1 = eine Zeile runter, sonst 0.</summary>
        public int MenuStep => (menuDown.WasPressedThisFrame() ? 1 : 0) - (menuUp.WasPressedThisFrame() ? 1 : 0);

        void Awake()
        {
            players = new[]
            {
                new PlayerActions("Player1", "w", "s", "a", "d", "space"),
                new PlayerActions("Player2", "upArrow", "downArrow", "leftArrow", "rightArrow", "rightCtrl", "numpad0", "period"),
                new PlayerActions("Player3"),
                new PlayerActions("Player4")
            };
            confirm = Button("Confirm", "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Keyboard>/space",
                "<Gamepad>/start", "<Gamepad>/buttonSouth");
            submit = Button("Submit", "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Gamepad>/start", "<Gamepad>/buttonSouth");
            skip = Button("Skip", "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Gamepad>/start", "<Gamepad>/buttonNorth");
            pause = Button("Pause", "<Keyboard>/escape", "<Gamepad>/start");
            menuUp = Button("MenuUp", "<Keyboard>/w", "<Keyboard>/upArrow", "<Gamepad>/dpad/up", "<Gamepad>/leftStick/up");
            menuDown = Button("MenuDown", "<Keyboard>/s", "<Keyboard>/downArrow", "<Gamepad>/dpad/down", "<Gamepad>/leftStick/down");
            buttons = new[] { confirm, submit, skip, pause, menuUp, menuDown };
        }

        /// <summary>Verteilt die Gamepads neu, wenn sich die Zahl der Spieler ändert.</summary>
        public void SetPlayers(int count)
        {
            if (count == seats.Players) return;
            seats = new GamepadSeats(count);
            foreach (Gamepad pad in Gamepad.all) seats.Connect(pad.deviceId);
            AssignDevices();
        }

        static InputAction Button(string name, params string[] paths)
        {
            var action = new InputAction(name, InputActionType.Button);
            foreach (string path in paths) action.AddBinding(path);
            return action;
        }

        void OnEnable()
        {
            foreach (Gamepad pad in Gamepad.all) seats.Connect(pad.deviceId);
            AssignDevices();
            foreach (PlayerActions player in players) player.Map.Enable();
            foreach (InputAction button in buttons) button.Enable();
            InputSystem.onDeviceChange += OnDeviceChange;
        }

        void OnDisable()
        {
            InputSystem.onDeviceChange -= OnDeviceChange;
            foreach (PlayerActions player in players) player.Map.Disable();
            foreach (InputAction button in buttons) button.Disable();
            InputSystem.ResetHaptics();
        }

        void OnDestroy()
        {
            foreach (PlayerActions player in players) player.Map.Dispose();
            foreach (InputAction button in buttons) button.Dispose();
        }

        /// <summary>Lässt das Gamepad eines Spielers vibrieren. Online spürt man nur das eigene Auto.</summary>
        /// <param name="deep">Tiefes Brummen, 0 bis 1</param>
        /// <param name="fine">Feines Surren, 0 bis 1</param>
        public void Rumble(int player, float deep, float fine, float seconds)
        {
            if (IsOnline && player != OnlinePlayer) return;
            Buzz buzz = buzzes[player];
            if (deep + fine < buzz.Deep + buzz.Fine && Time.unscaledTime < buzz.EndsAt) return;
            buzzes[player] = new Buzz { Deep = deep, Fine = fine, EndsAt = Time.unscaledTime + seconds, IsOn = true };
            SetMotors(player, deep, fine);
        }

        void StopFinishedRumbles()
        {
            for (int player = 0; player < buzzes.Length; player++)
            {
                if (!buzzes[player].IsOn || Time.unscaledTime < buzzes[player].EndsAt && Time.timeScale > 0f) continue;
                buzzes[player] = default;
                SetMotors(player, 0f, 0f);
            }
        }

        void SetMotors(int player, float deep, float fine)
        {
            foreach (Gamepad pad in Gamepad.all)
                if (IsOnline || seats.DeviceOf(player) == pad.deviceId) pad.SetMotorSpeeds(deep, fine);
        }

        struct Buzz
        {
            public float Deep;
            public float Fine;
            public float EndsAt;
            public bool IsOn;
        }

        void Update()
        {
            StopFinishedRumbles();
            if (IsOnline) return;
            for (int i = 0; i < cars.Length; i++)
            {
                if (DrivingEnabled)
                    cars[i].SetInput(players[i].Throttle.ReadValue<float>(), players[i].Steer.ReadValue<float>(), players[i].Boost.IsPressed());
                else
                    cars[i].SetInput(0f, 0f);
            }
        }

        void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (device is Keyboard)
            {
                AssignDevices();
                return;
            }
            if (device is not Gamepad) return;

            bool changed = change switch
            {
                InputDeviceChange.Added or InputDeviceChange.Reconnected => seats.Connect(device.deviceId),
                InputDeviceChange.Removed or InputDeviceChange.Disconnected => seats.Disconnect(device.deviceId),
                _ => false
            };
            if (!changed) return;

            // Ein überzähliges Gamepad rückt nach, sobald ein Platz frei wird.
            foreach (Gamepad pad in Gamepad.all)
                if (pad.added && pad.enabled && pad != device) seats.Connect(pad.deviceId);
            AssignDevices();
        }

        void AssignDevices()
        {
            for (int i = 0; i < players.Length; i++)
            {
                InputDevice pad = InputSystem.GetDeviceById(seats.DeviceOf(i));
                InputDevice keyboard = Keyboard.current;
                players[i].Map.devices = (keyboard, pad) switch
                {
                    (not null, not null) => new[] { keyboard, pad },
                    (not null, null) => new[] { keyboard },
                    (null, not null) => new[] { pad },
                    _ => new InputDevice[0]
                };
            }
        }

        sealed class PlayerActions
        {
            public readonly InputActionMap Map;
            public readonly InputAction Throttle;
            public readonly InputAction Steer;
            public readonly InputAction Boost;

            public PlayerActions(string name, string forward, string back, string left, string right, params string[] boostKeys) : this(name)
            {
                AddAxis(Throttle, $"<Keyboard>/{back}", $"<Keyboard>/{forward}");
                AddAxis(Steer, $"<Keyboard>/{left}", $"<Keyboard>/{right}");
                foreach (string key in boostKeys) Boost.AddBinding($"<Keyboard>/{key}");
            }

            /// <summary>Nur Gamepad.</summary>
            public PlayerActions(string name)
            {
                Map = new InputActionMap(name);

                Throttle = Map.AddAction("Throttle", InputActionType.Value, expectedControlLayout: "Axis");
                AddAxis(Throttle, "<Gamepad>/leftTrigger", "<Gamepad>/rightTrigger");
                AddAxis(Throttle, "<Gamepad>/buttonEast", "<Gamepad>/buttonSouth");

                Steer = Map.AddAction("Steer", InputActionType.Value, expectedControlLayout: "Axis");
                AddAxis(Steer, "<Gamepad>/dpad/left", "<Gamepad>/dpad/right");
                Steer.AddBinding("<Gamepad>/leftStick/x", processors: "axisDeadzone(min=0.15,max=0.95)");

                Boost = Map.AddAction("Boost", InputActionType.Button);
                Boost.AddBinding("<Gamepad>/rightShoulder");
                Boost.AddBinding("<Gamepad>/buttonWest");
            }

            static void AddAxis(InputAction action, string negative, string positive) =>
                action.AddCompositeBinding("1DAxis").With("Negative", negative).With("Positive", positive);
        }
    }
}
