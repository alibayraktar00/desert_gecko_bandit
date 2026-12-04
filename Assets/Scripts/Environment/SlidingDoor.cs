using DesertGecko.Effects;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Yukarı kayarak açılan demir kapı (ışık alıcısı, alarm). Open değişince hedefe doğru kayar; çarpışması da onunla
    /// gider. Kapanırken altında kalan ezilmez: kapı Default katmanında, oyuncuyu iter. Kapanıp oturunca toz kalkar.
    /// </summary>
    public class SlidingDoor : MonoBehaviour
    {
        [SerializeField] float lift = 3f;
        [SerializeField] float openSpeed = 6f, closeSpeed = 4f;
        [SerializeField] AudioClip moveSound, slamSound;
        [SerializeField] bool startOpen;

        Vector3 closedPos;
        bool open, wasMoving;
        float offset;

        public bool Open
        {
            get => open;
            set
            {
                if (open == value)
                    return;
                open = value;
                OneShotSound.Play(moveSound, 0.5f);
            }
        }

        public void Configure(float liftBy, bool beginsOpen)
        {
            lift = liftBy;
            startOpen = beginsOpen;
        }

        void Awake()
        {
            closedPos = transform.position;
            open = startOpen;
            offset = open ? lift : 0f;
            transform.position = closedPos + Vector3.up * offset;
        }

        void Update()
        {
            float target = open ? lift : 0f;
            bool moving = !Mathf.Approximately(offset, target);
            offset = Mathf.MoveTowards(offset, target, (open ? openSpeed : closeSpeed) * Time.deltaTime);
            transform.position = closedPos + Vector3.up * offset;
            if (wasMoving && !moving && !open)
            {
                OneShotSound.Play(slamSound, 0.6f);
                PixelBurst.Spawn(closedPos, new Color(0.55f, 0.45f, 0.35f), 6, 2.5f, 0.4f);
                CameraShake.AddAt(closedPos, 0.12f);
            }
            wasMoving = moving;
        }
    }
}
