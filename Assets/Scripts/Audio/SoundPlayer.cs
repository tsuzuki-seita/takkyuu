using UnityEngine;

namespace Takkyuu
{
    [RequireComponent(typeof(AudioSource))]
    public class SoundPlayer : MonoBehaviour
    {
        [Header("未設定の場合は自動生成した音を使用")]
        [SerializeField] private AudioClip serveCue;
        [SerializeField] private AudioClip myHit;
        [SerializeField] private AudioClip opponentHit;
        [SerializeField] private AudioClip point;
        [SerializeField] private AudioClip miss;
        [SerializeField] private AudioClip lockWarning;
        [SerializeField] private AudioClip win;
        [SerializeField] private AudioClip lose;

        private AudioSource source;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            if (serveCue == null) serveCue = ProceduralSound.ServeCue();
            if (myHit == null) myHit = ProceduralSound.MyHit();
            if (opponentHit == null) opponentHit = ProceduralSound.OpponentHit();
            if (point == null) point = ProceduralSound.Point();
            if (miss == null) miss = ProceduralSound.Miss();
            if (lockWarning == null) lockWarning = ProceduralSound.LockWarning();
            if (win == null) win = ProceduralSound.Win();
            if (lose == null) lose = ProceduralSound.Lose();
        }

        public void PlayServeCue() => source.PlayOneShot(serveCue);
        public void PlayMyHit() => source.PlayOneShot(myHit);
        public void PlayOpponentHit() => source.PlayOneShot(opponentHit);
        public void PlayPoint() => source.PlayOneShot(point);
        public void PlayMiss() => source.PlayOneShot(miss);
        public void PlayLockWarning() => source.PlayOneShot(lockWarning);
        public void PlayWin() => source.PlayOneShot(win);
        public void PlayLose() => source.PlayOneShot(lose);
    }
}
