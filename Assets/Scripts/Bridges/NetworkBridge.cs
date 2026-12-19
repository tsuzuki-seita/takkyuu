using System;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Takkyuu
{
    public class NetworkBridge : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void TK_NetInit(string target);
        [DllImport("__Internal")] private static extern void TK_NetHost(string room);
        [DllImport("__Internal")] private static extern void TK_NetJoin(string room);
        [DllImport("__Internal")] private static extern void TK_NetSend(string json);
        [DllImport("__Internal")] private static extern void TK_NetDropConnection();
        [DllImport("__Internal")] private static extern void TK_NetClose();
        [DllImport("__Internal")] private static extern void TK_SetCopyArea(string text, float xMin, float yMin, float xMax, float yMax);
        [DllImport("__Internal")] private static extern string TK_GetRoomParam();
        [DllImport("__Internal")] private static extern string TK_GetPageUrl();
#endif

        public event Action<string> RoomReady;
        public event Action Connected;
        public event Action Closed;
        public event Action<string> Error;
        public event Action<string> MessageReceived;
        public event Action<bool> UrlCopied;

        private void Awake()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            TK_NetInit(gameObject.name);
#endif
        }

        public void Host(string room)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            TK_NetHost(room);
#else
            Error?.Invoke("editor");
#endif
        }

        public void Join(string room)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            TK_NetJoin(room);
#else
            Error?.Invoke("editor");
#endif
        }

        public void Send(string json)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            TK_NetSend(json);
#endif
        }

        public void DropConnection()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            TK_NetDropConnection();
#endif
        }

        public void Close()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            TK_NetClose();
#endif
        }

        // タップ位置がこの範囲（画面比 0〜1）に入った時、.jslib がタップイベント内で直接コピーする
        public void SetCopyArea(string text, Rect area)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            TK_SetCopyArea(text, area.xMin, area.yMin, area.xMax, area.yMax);
#endif
        }

        public string GetRoomParam()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return TK_GetRoomParam();
#else
            return string.Empty;
#endif
        }

        public string GetRoomUrl(string room)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return TK_GetPageUrl() + "?room=" + room;
#else
            return "?room=" + room;
#endif
        }

        // .jslib の SendMessage から呼ばれるため、メソッド名を変更しないこと
        private void OnRoomReady(string room) => RoomReady?.Invoke(room);
        private void OnNetConnected(string _) => Connected?.Invoke();
        private void OnNetClosed(string _) => Closed?.Invoke();
        private void OnNetError(string type) => Error?.Invoke(type);
        private void OnNetMessage(string json) => MessageReceived?.Invoke(json);
        private void OnUrlCopied(string ok) => UrlCopied?.Invoke(ok == "1");
    }
}
