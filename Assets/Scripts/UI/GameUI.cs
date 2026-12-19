using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Takkyuu
{
    public class GameUI : MonoBehaviour
    {
        private const int MaxLogLines = 9;
        private const float LeaveConfirmSec = 2.5f;
        private const float GaugeThresholdPosition = 0.6f;

        [Header("共通")]
        [SerializeField] private Image background;

        [Header("ロビー")]
        [SerializeField] private GameObject lobbyPanel;
        [SerializeField] private GameObject gateGroup;
        [SerializeField] private Button gateButton;
        [SerializeField] private Text gateMessage;
        [SerializeField] private Button skipSensorButton;
        [SerializeField] private GameObject menuGroup;
        [SerializeField] private Button hostButton;
        [SerializeField] private InputField roomInput;
        [SerializeField] private Button joinButton;
        [SerializeField] private Button localButton;
        [SerializeField] private GameObject hostGroup;
        [SerializeField] private Text roomIdText;
        [SerializeField] private Button copyUrlButton;
        [SerializeField] private Text copyUrlLabel;
        [SerializeField] private Button cancelButton;
        [SerializeField] private Text lobbyStatusText;

        [Header("対戦")]
        [SerializeField] private GameObject gamePanel;
        [SerializeField] private Text myScoreText;
        [SerializeField] private Text opponentScoreText;
        [SerializeField] private Text turnText;
        [SerializeField] private Text turnHintText;
        [SerializeField] private Text rallyText;
        [SerializeField] private GameObject timerGauge;
        [SerializeField] private RectTransform timerFill;
        [SerializeField] private RectTransform accelFill;
        [SerializeField] private Image accelFillImage;
        [SerializeField] private Text swingStateText;
        [SerializeField] private Button leaveButton;
        [SerializeField] private Text leaveLabel;

        [Header("リザルト")]
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private Text resultText;
        [SerializeField] private Text finalScoreText;
        [SerializeField] private Text maxRallyText;
        [SerializeField] private Button rematchButton;
        [SerializeField] private Button resultLeaveButton;

        [Header("調整・デバッグ")]
        [SerializeField] private Button debugToggleButton;
        [SerializeField] private GameObject debugBody;
        [SerializeField] private Slider windowSlider;
        [SerializeField] private Text windowValueText;
        [SerializeField] private Slider thresholdSlider;
        [SerializeField] private Text thresholdValueText;
        [SerializeField] private Text settingsNoteText;
        [SerializeField] private HoldButton testSwingButton;
        [SerializeField] private Text logText;

        [Header("背景色")]
        [SerializeField] private Color lobbyColor = new Color32(15, 27, 45, 255);
        [SerializeField] private Color waitColor = new Color32(38, 50, 69, 255);
        [SerializeField] private Color serveColor = new Color32(20, 92, 158, 255);
        [SerializeField] private Color swingColor = new Color32(204, 72, 16, 255);
        [SerializeField] private Color winColor = new Color32(20, 112, 74, 255);
        [SerializeField] private Color loseColor = new Color32(84, 44, 78, 255);

        private readonly Queue<string> logLines = new Queue<string>();
        private float leaveConfirmUntil;

        public event Action GatePressed;
        public event Action SkipSensorPressed;
        public event Action HostPressed;
        public event Action<string> JoinPressed;
        public event Action LocalPressed;
        public event Action CancelPressed;
        public event Action LeavePressed;
        public event Action RematchPressed;
        public event Action<float, float> SettingsChanged;

        public bool IsTestSwingHeld => testSwingButton.IsHeld;
        public bool IsGateVisible => gateGroup.activeInHierarchy;
        public bool IsHostGroupVisible => hostGroup.activeInHierarchy;

        private void Awake()
        {
            gateButton.onClick.AddListener(() => GatePressed?.Invoke());
            skipSensorButton.onClick.AddListener(() => SkipSensorPressed?.Invoke());
            hostButton.onClick.AddListener(() => HostPressed?.Invoke());
            joinButton.onClick.AddListener(() => JoinPressed?.Invoke(roomInput.text));
            localButton.onClick.AddListener(() => LocalPressed?.Invoke());
            cancelButton.onClick.AddListener(() => CancelPressed?.Invoke());
            leaveButton.onClick.AddListener(OnLeaveClicked);
            resultLeaveButton.onClick.AddListener(() => LeavePressed?.Invoke());
            rematchButton.onClick.AddListener(() => RematchPressed?.Invoke());
            debugToggleButton.onClick.AddListener(() => debugBody.SetActive(!debugBody.activeSelf));
            windowSlider.onValueChanged.AddListener(_ => OnSliderChanged());
            thresholdSlider.onValueChanged.AddListener(_ => OnSliderChanged());
            debugBody.SetActive(false);
            logText.text = string.Empty;
        }

        private void Update()
        {
            if (leaveConfirmUntil > 0f && Time.unscaledTime > leaveConfirmUntil) ResetLeaveConfirm();
        }

        public void ShowGate(string message, bool canSkip)
        {
            ShowLobbyGroup(gateGroup);
            gateMessage.text = message;
            skipSensorButton.gameObject.SetActive(canSkip);
            lobbyStatusText.text = string.Empty;
        }

        public void ShowMenu(string status)
        {
            ShowLobbyGroup(menuGroup);
            lobbyStatusText.text = status;
        }

        public void ShowHosting(string room)
        {
            ShowLobbyGroup(hostGroup);
            roomIdText.text = room;
            copyUrlLabel.text = "招待URLをコピー";
        }

        public void SetLobbyStatus(string status) => lobbyStatusText.text = status;
        public void SetRoomInput(string room) => roomInput.text = room;
        public void SetMenuInteractable(bool value)
        {
            hostButton.interactable = value;
            joinButton.interactable = value;
            localButton.interactable = value;
            roomInput.interactable = value;
        }

        public void ShowCopyResult(bool ok) => copyUrlLabel.text = ok ? "コピーしました" : "コピーできませんでした";

        public Rect GetCopyButtonArea()
        {
            var corners = new Vector3[4];
            ((RectTransform)copyUrlButton.transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x / Screen.width, corners[0].y / Screen.height,
                corners[2].x / Screen.width, corners[2].y / Screen.height);
        }

        public void RenderMatch(MatchState state, bool isHost)
        {
            int mine = isHost ? state.hostScore : state.guestScore;
            int theirs = isHost ? state.guestScore : state.hostScore;
            if (state.phase == MatchPhase.Finished)
            {
                ShowResult(mine, theirs, state.maxRally);
                return;
            }

            ShowPanel(gamePanel);
            myScoreText.text = mine.ToString();
            opponentScoreText.text = theirs.ToString();
            rallyText.text = state.rally > 0 ? $"ラリー {state.rally}" : $"{state.winScore}点先取";
            bool myTurn = state.hostTurn == isHost;
            timerGauge.SetActive(state.phase == MatchPhase.Rally && myTurn);

            switch (state.phase)
            {
                case MatchPhase.Ready:
                    SetTurn("まもなく開始", myTurn ? "最初はあなたのサーブ" : "最初は相手のサーブ", waitColor);
                    break;
                case MatchPhase.Serve:
                    if (myTurn) SetTurn("あなたのサーブ", "スマホを振って開始", serveColor);
                    else SetTurn("相手のサーブ", "打球音を待とう", waitColor);
                    break;
                case MatchPhase.Rally:
                    if (myTurn) SetTurn("今だ！振れ！", "時間内に打ち返そう", swingColor);
                    else SetTurn("相手のターン", "打球音を待とう", waitColor);
                    break;
                case MatchPhase.Point:
                    if (state.eventByHost == isHost) SetTurn("得点！", "相手が返せなかった", winColor);
                    else SetTurn("失点…", "返球が間に合わなかった", loseColor);
                    break;
            }
        }

        public void ShowSwingSent()
        {
            timerGauge.SetActive(false);
            SetTurn("相手のターン", "打球音を待とう", waitColor);
        }

        public void RenderRealtime(float magnitude, float threshold, SwingState swingState, float remaining01, bool sensorAlive)
        {
            SetFill(accelFill, magnitude / threshold * GaugeThresholdPosition);
            SetFill(timerFill, remaining01);
            accelFillImage.color = swingState == SwingState.Locked ? new Color32(230, 70, 90, 255)
                : swingState == SwingState.Swinging ? new Color32(255, 196, 61, 255)
                : new Color32(96, 200, 255, 255);
            string label = swingState == SwingState.Locked ? "連続動作ロック中：一度止めて！"
                : swingState == SwingState.Swinging ? "スイング中"
                : sensorAlive ? "待機" : "センサー反応なし";
            if (swingStateText.text != label) swingStateText.text = label;
        }

        public void RenderSettings(float window, float threshold, bool editable)
        {
            windowSlider.SetValueWithoutNotify(window);
            thresholdSlider.SetValueWithoutNotify(threshold);
            windowSlider.interactable = editable;
            thresholdSlider.interactable = editable;
            settingsNoteText.text = editable ? "変更は相手にも反映されます" : "変更できるのはホストだけです";
            RenderSliderValues();
        }

        public void Log(string message)
        {
            logLines.Enqueue($"{Time.unscaledTime:0.0} {message}");
            while (logLines.Count > MaxLogLines) logLines.Dequeue();
            logText.text = string.Join("\n", logLines);
            Debug.Log(message);
        }

        private void ShowResult(int mine, int theirs, int maxRally)
        {
            bool won = mine > theirs;
            ShowPanel(resultPanel);
            background.color = won ? winColor : loseColor;
            resultText.text = won ? "勝利！" : "敗北…";
            finalScoreText.text = $"{mine} - {theirs}";
            maxRallyText.text = $"最大ラリー {maxRally}回";
        }

        private void ShowLobbyGroup(GameObject group)
        {
            ShowPanel(lobbyPanel);
            background.color = lobbyColor;
            gateGroup.SetActive(group == gateGroup);
            menuGroup.SetActive(group == menuGroup);
            hostGroup.SetActive(group == hostGroup);
        }

        private void ShowPanel(GameObject panel)
        {
            if (panel.activeSelf) return;
            ResetLeaveConfirm();
            lobbyPanel.SetActive(panel == lobbyPanel);
            gamePanel.SetActive(panel == gamePanel);
            resultPanel.SetActive(panel == resultPanel);
        }

        private void SetTurn(string title, string hint, Color color)
        {
            turnText.text = title;
            turnHintText.text = hint;
            background.color = color;
        }

        private void OnLeaveClicked()
        {
            if (leaveConfirmUntil > 0f)
            {
                ResetLeaveConfirm();
                LeavePressed?.Invoke();
                return;
            }
            leaveConfirmUntil = Time.unscaledTime + LeaveConfirmSec;
            leaveLabel.text = "もう一度で退出";
        }

        private void ResetLeaveConfirm()
        {
            leaveConfirmUntil = 0f;
            leaveLabel.text = "退出";
        }

        private void OnSliderChanged()
        {
            RenderSliderValues();
            SettingsChanged?.Invoke(windowSlider.value, thresholdSlider.value);
        }

        private void RenderSliderValues()
        {
            windowValueText.text = $"{windowSlider.value:0.00} 秒";
            thresholdValueText.text = $"{thresholdSlider.value:0.0} m/s²";
        }

        private static void SetFill(RectTransform fill, float ratio)
        {
            fill.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
        }
    }
}
