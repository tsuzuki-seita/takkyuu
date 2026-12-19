using System;
using System.Globalization;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Takkyuu
{
    public class MotionBridge : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void TK_MotionInit(string target);
        [DllImport("__Internal")] private static extern void TK_MotionArm(int armed);
        [DllImport("__Internal")] private static extern void TK_Vibrate(int ms);
#endif

        public event Action<string> PermissionResult;
        public event Action<float, float> Sample;

        private void Awake()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            TK_MotionInit(gameObject.name);
#endif
        }

        // iOS の制約により、実際の権限要求は .jslib が次のタップを直接受けて行う
        public void SetPermissionArmed(bool armed)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            TK_MotionArm(armed ? 1 : 0);
#endif
        }

        public void RequestPermissionOutsideBrowser()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            PermissionResult?.Invoke("granted");
#endif
        }

        public void Vibrate(int milliseconds)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            TK_Vibrate(milliseconds);
#endif
        }

        // .jslib の SendMessage から呼ばれるため、メソッド名を変更しないこと
        private void OnMotionPermission(string result) => PermissionResult?.Invoke(result);

        private void OnMotionSample(string csv)
        {
            string[] parts = csv.Split(',');
            if (parts.Length != 4) return;
            float x = Parse(parts[0]);
            float y = Parse(parts[1]);
            float z = Parse(parts[2]);
            Sample?.Invoke(Mathf.Sqrt(x * x + y * y + z * z), Parse(parts[3]));
        }

        private static float Parse(string value) => float.Parse(value, CultureInfo.InvariantCulture);
    }
}
