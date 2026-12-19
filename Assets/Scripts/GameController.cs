using System;
using UnityEngine;

namespace Takkyuu
{
    public class GameController : MonoBehaviour
    {
        private enum Mode { None, Host, Guest, Local }

        private const float PingIntervalSec = 1f;
        private const float SettingsSyncIntervalSec = 0.2f;
        private const float SensorAliveSec = 0.5f;
        private const float SuspendDetectSec = 1f;
        private const int MaxRoomIdRetries = 5;

        [Header("参照")]
        [SerializeField] private GameUI ui;
        [SerializeField] private MotionBridge motion;
        [SerializeField] private NetworkBridge network;
        [SerializeField] private SoundPlayer sound;

        [Header("ルール")]
        [SerializeField] private int winScore = 3;
        [SerializeField] private float returnWindowSec = 1.5f;
        [SerializeField] private float intermissionSec = 1.8f;

        [Header("スイング判定")]
        [SerializeField] private float swingThreshold = 12f;
        [SerializeField] private float maxContinuousSwingSec = 1.0f;
        [SerializeField] private float unlockHoldSec = 0.15f;
        [Tooltip("振り続けている途中で、しきい値を下回っても継続とみなす最大時間。0 なら少しでも下回った時点で計測をやり直す")]
        [SerializeField] private float swingGapToleranceSec = 0.12f;

        [Header("通信")]
        [SerializeField] private float networkGraceSec = 1.5f;
        [SerializeField] private float disconnectTimeoutSec = 8f;

        [Header("その他")]
        [SerializeField] private int hitVibrationMs = 40;
        [SerializeField, Range(0f, 1f)] private float localOpponentReturnRate = 0.85f;

        private Mode mode = Mode.None;
        private SwingDetector detector;
        private MatchEngine engine;
        private LocalOpponent localOpponent;
        private MatchState view;
        private int viewTurnId;
        private int actedTurnId;
        private float turnElapsed;
        private bool connected;
        private float lastReceiveTime;
        private float nextPingTime;
        private float nextSettingsSyncTime;
        private bool settingsDirty;
        private bool copyAreaActive;
        private float lastSampleTime = float.NegativeInfinity;
        private string roomId = string.Empty;
        private int roomIdRetries;

        private bool IsAuthority => mode == Mode.Host || mode == Mode.Local;
        private bool IsMyTurn => view != null && view.hostTurn == IsAuthority;
        private bool IsSensorAlive => Time.unscaledTime - lastSampleTime < SensorAliveSec;
        private bool IsTestSwingHeld => ui.IsTestSwingHeld || Input.GetKey(KeyCode.Space);

        private void Awake()
        {
            Application.runInBackground = true;
            detector = new SwingDetector(swingThreshold, maxContinuousSwingSec, unlockHoldSec, swingGapToleranceSec);
            detector.SwingActive += OnSwingActive;
            detector.LockedEntered += OnSwingLocked;

            motion.PermissionResult += OnPermissionResult;
            motion.Sample += OnMotionSample;
            network.RoomReady += OnRoomReady;
            network.Connected += OnConnected;
            network.Closed += OnDisconnected;
            network.Error += OnNetworkError;
            network.MessageReceived += OnNetworkMessage;
            network.UrlCopied += ui.ShowCopyResult;

            ui.GatePressed += motion.RequestPermissionOutsideBrowser;
            ui.SkipSensorPressed += EnterLobby;
            ui.HostPressed += StartHosting;
            ui.JoinPressed += JoinRoom;
            ui.LocalPressed += StartLocal;
            ui.CancelPressed += () => ReturnToMenu(string.Empty);
            ui.LeavePressed += () => ReturnToMenu(string.Empty);
            ui.RematchPressed += RequestRematch;
            ui.SettingsChanged += OnSettingsChanged;
        }

        private void Start()
        {
            ui.RenderSettings(returnWindowSec, swingThreshold, true);
            ui.ShowGate("最初にここをタップ", false);
            motion.SetPermissionArmed(true);
        }

        private void Update()
        {
            FeedDetectorWithoutSensor();

            turnElapsed += Time.deltaTime;
            if (IsAuthority && engine != null)
            {
                engine.Tick(Time.deltaTime);
                if (mode == Mode.Local) localOpponent.Tick(Time.deltaTime);
            }
            else if (mode == Mode.Guest)
            {
                CheckGuestMiss();
            }

            SyncSettings();
            UpdateHeartbeat();
            UpdateCopyArea();

            float remaining = view != null && view.window > 0f ? 1f - turnElapsed / view.window : 0f;
            ui.RenderRealtime(detector.Magnitude, detector.Threshold, detector.State, remaining, IsSensorAlive);
        }

        private void UpdateCopyArea()
        {
            if (ui.IsHostGroupVisible) network.SetCopyArea(network.GetRoomUrl(roomId), ui.GetCopyButtonArea());
            else if (copyAreaActive) network.SetCopyArea(string.Empty, Rect.zero);
            copyAreaActive = ui.IsHostGroupVisible;
        }

        private void OnPermissionResult(string result)
        {
            ui.Log("センサー許可: " + result);
            if (!ui.IsGateVisible) return;
            if (result == "granted")
            {
                EnterLobby();
                return;
            }
            string message = result == "insecure" ? "センサーはHTTPSのページでのみ使えます"
                : result == "unsupported" ? "この端末はセンサーに対応していません"
                : "センサーが許可されませんでした。ページを開き直すか、ブラウザの設定を確認してください";
            ui.ShowGate(message, true);
        }

        private void EnterLobby()
        {
            motion.SetPermissionArmed(false);
            ui.ShowMenu(string.Empty);
            string room = network.GetRoomParam();
            if (string.IsNullOrEmpty(room)) return;
            ui.SetRoomInput(room);
            JoinRoom(room);
        }

        private void OnMotionSample(float magnitude, float deltaTime)
        {
            lastSampleTime = Time.unscaledTime;
            if (!IsTestSwingHeld) detector.Feed(magnitude, deltaTime);
        }

        private void FeedDetectorWithoutSensor()
        {
            if (IsTestSwingHeld) detector.Feed(detector.Threshold * 1.4f, Time.deltaTime);
            else if (!IsSensorAlive) detector.Feed(0f, Time.deltaTime);
        }

        private void OnSwingLocked()
        {
            ui.Log("連続動作ロック");
            if (view != null && view.phase != MatchPhase.Finished) sound.PlayLockWarning();
        }

        private void OnSwingActive(float strength)
        {
            if (view == null || !IsMyTurn || actedTurnId == view.turnId) return;
            if (view.phase != MatchPhase.Serve && view.phase != MatchPhase.Rally) return;
            if (view.phase == MatchPhase.Rally && turnElapsed > view.window) return;

            int turnId = view.turnId;
            actedTurnId = turnId;
            sound.PlayMyHit();
            motion.Vibrate(hitVibrationMs);
            ui.Log($"打球 {strength:0.0} m/s² / {turnElapsed:0.00}秒");
            if (IsAuthority)
            {
                engine.TrySwing(true, turnId, turnElapsed, strength);
                return;
            }
            ui.ShowSwingSent();
            Send(new NetMessage { type = NetMessage.Swing, turnId = turnId, elapsed = turnElapsed, strength = strength });
        }

        private void CheckGuestMiss()
        {
            if (view == null || view.phase != MatchPhase.Rally || !IsMyTurn) return;
            if (actedTurnId == view.turnId || turnElapsed <= view.window) return;
            actedTurnId = view.turnId;
            Send(new NetMessage { type = NetMessage.Miss, turnId = view.turnId });
        }

        private void StartHosting()
        {
            mode = Mode.Host;
            roomIdRetries = 0;
            ui.SetMenuInteractable(false);
            ui.SetLobbyStatus("部屋を準備しています…");
            OpenNewRoom();
        }

        private void OpenNewRoom()
        {
            roomId = UnityEngine.Random.Range(1000, 10000).ToString();
            network.Host(roomId);
        }

        private void OnRoomReady(string room)
        {
            if (mode != Mode.Host) return;
            ui.SetMenuInteractable(true);
            ShowHostWaiting("相手の参加を待っています…");
            ui.Log("部屋を作成: " + room);
        }

        private void ShowHostWaiting(string status)
        {
            ui.ShowHosting(roomId);
            ui.SetLobbyStatus(status);
        }

        private void JoinRoom(string room)
        {
            room = room.Trim();
            if (room.Length != 4 || !int.TryParse(room, out int number) || number < 0)
            {
                ui.SetLobbyStatus("4桁の数字を入力してください");
                return;
            }
            mode = Mode.Guest;
            ui.SetMenuInteractable(false);
            ui.SetLobbyStatus($"部屋 {room} に接続しています…");
            network.Join(room);
        }

        private void StartLocal()
        {
            mode = Mode.Local;
            localOpponent = new LocalOpponent(localOpponentReturnRate);
            localOpponent.MessageSent += HandleMessage;
            BeginMatchAsAuthority();
        }

        private void BeginMatchAsAuthority()
        {
            ResetView();
            engine = new MatchEngine(winScore, returnWindowSec, swingThreshold, intermissionSec, networkGraceSec);
            engine.Changed += OnEngineChanged;
            engine.StartMatch();
        }

        private void OnEngineChanged(MatchState state)
        {
            if (mode == Mode.Local) localOpponent.OnState(state);
            else Send(new NetMessage { type = NetMessage.State, state = state });
            ApplyState(state);
        }

        private void ApplyState(MatchState state)
        {
            view = state;
            detector.Threshold = state.swingThreshold;
            ui.RenderSettings(state.returnWindowSec, state.swingThreshold, IsAuthority);
            if (state.turnId == viewTurnId) return;

            viewTurnId = state.turnId;
            turnElapsed = 0f;
            ui.RenderMatch(state, IsAuthority);
            PlayStateSound(state);
        }

        private void PlayStateSound(MatchState state)
        {
            bool byMe = state.eventByHost == IsAuthority;
            if (state.phase == MatchPhase.Finished)
            {
                if (byMe) sound.PlayWin();
                else sound.PlayLose();
            }
            else if (state.lastEvent == MatchEvent.Point)
            {
                if (byMe) sound.PlayPoint();
                else sound.PlayMiss();
            }
            else if (state.lastEvent == MatchEvent.Hit)
            {
                if (!byMe) sound.PlayOpponentHit();
            }
            else if (state.phase == MatchPhase.Serve && IsMyTurn)
            {
                sound.PlayServeCue();
            }
        }

        private void RequestRematch()
        {
            if (IsAuthority) engine?.StartMatch();
            else Send(new NetMessage { type = NetMessage.Rematch });
        }

        private void OnConnected()
        {
            connected = true;
            lastReceiveTime = Time.unscaledTime;
            ui.SetMenuInteractable(true);
            ui.Log("接続しました");
            if (mode == Mode.Guest)
            {
                ui.SetLobbyStatus("接続しました。開始を待っています…");
                Send(new NetMessage { type = NetMessage.Hello });
            }
        }

        private void OnDisconnected()
        {
            if (!connected) return;
            connected = false;
            ui.Log("切断されました");
            if (mode == Mode.Host)
            {
                engine = null;
                ResetView();
                ui.RenderSettings(returnWindowSec, swingThreshold, true);
                ShowHostWaiting("相手が切断しました。同じIDで再参加できます");
                return;
            }
            ReturnToMenu("相手との接続が切れました");
        }

        private void OnNetworkError(string type)
        {
            ui.Log("通信エラー: " + type);
            if (connected || mode == Mode.None || mode == Mode.Local) return;
            if (type == "unavailable-id" && mode == Mode.Host && roomIdRetries++ < MaxRoomIdRetries && !ui.IsHostGroupVisible)
            {
                OpenNewRoom();
                return;
            }
            // 待機中のシグナリング切断は .jslib 側で自動再接続する
            if (mode == Mode.Host && ui.IsHostGroupVisible) return;

            string message = type == "peer-unavailable" ? "部屋が見つかりません。IDを確認してください"
                : type == "timeout" ? "接続できませんでした。両方の端末を同じWi-Fiにつないで試してください"
                : type == "peerjs-not-loaded" ? "通信機能を読み込めませんでした。ページを再読み込みしてください"
                : type == "browser-incompatible" ? "このブラウザは通信対戦に対応していません"
                : type == "editor" ? "通信対戦はWebGLビルドで動作します。ここでは練習モードを使ってください"
                : $"通信エラーが発生しました（{type}）";
            ReturnToMenu(message);
        }

        private void OnNetworkMessage(string json)
        {
            lastReceiveTime = Time.unscaledTime;
            NetMessage message;
            try
            {
                message = JsonUtility.FromJson<NetMessage>(json);
            }
            catch (ArgumentException)
            {
                ui.Log("不正なメッセージを無視しました");
                return;
            }
            if (message != null) HandleMessage(message);
        }

        private void HandleMessage(NetMessage message)
        {
            if (mode == Mode.Guest)
            {
                if (message.type == NetMessage.State) ApplyState(message.state);
                else if (message.type == NetMessage.Full) ReturnToMenu("この部屋は満員です");
                return;
            }
            if (!IsAuthority) return;
            switch (message.type)
            {
                case NetMessage.Hello:
                    BeginMatchAsAuthority();
                    break;
                case NetMessage.Swing:
                    engine?.TrySwing(false, message.turnId, message.elapsed, message.strength);
                    break;
                case NetMessage.Miss:
                    engine?.ReportGuestMiss(message.turnId);
                    break;
                case NetMessage.Rematch:
                    if (engine != null && engine.State.phase == MatchPhase.Finished) engine.StartMatch();
                    break;
            }
        }

        private void Send(NetMessage message)
        {
            if (connected) network.Send(JsonUtility.ToJson(message));
        }

        private void UpdateHeartbeat()
        {
            if (!connected) return;
            float now = Time.unscaledTime;
            if (Time.unscaledDeltaTime > SuspendDetectSec) lastReceiveTime = now;
            if (now >= nextPingTime)
            {
                nextPingTime = now + PingIntervalSec;
                Send(new NetMessage { type = NetMessage.Ping });
            }
            if (now - lastReceiveTime <= disconnectTimeoutSec) return;
            network.DropConnection();
            OnDisconnected();
        }

        private void OnSettingsChanged(float window, float threshold)
        {
            if (mode == Mode.Guest && view != null) return;
            returnWindowSec = window;
            swingThreshold = threshold;
            detector.Threshold = threshold;
            settingsDirty = true;
        }

        private void SyncSettings()
        {
            if (!settingsDirty || Time.unscaledTime < nextSettingsSyncTime) return;
            settingsDirty = false;
            nextSettingsSyncTime = Time.unscaledTime + SettingsSyncIntervalSec;
            if (IsAuthority) engine?.SetSettings(returnWindowSec, swingThreshold);
        }

        private void ReturnToMenu(string status)
        {
            mode = Mode.None;
            connected = false;
            engine = null;
            localOpponent = null;
            ResetView();
            network.Close();
            detector.Threshold = swingThreshold;
            ui.RenderSettings(returnWindowSec, swingThreshold, true);
            ui.SetMenuInteractable(true);
            ui.ShowMenu(status);
        }

        private void ResetView()
        {
            view = null;
            viewTurnId = 0;
            actedTurnId = 0;
            turnElapsed = 0f;
        }
    }
}
