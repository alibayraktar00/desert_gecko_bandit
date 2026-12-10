using DesertGecko.Effects;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Harabe bankanın giriş kepengi (CeilingGate, dövüş odası kapısıyla aynı sistem): başta iner, kapı kapalı.
    /// Gila dışarıdan yaklaşınca kepenk makara takırtısıyla kalkar, sarma kutusunun ve duvarın arkasına girer.
    /// Gila içeri girip triggerX'i geçince kepenk önce titrer, sonra yerçekimiyle hızlanıp yere çakılır (sarsıntı,
    /// toz). Görünmez mühür (tırmanılmaz) dışarı çıkışı kapatır. Bir kez olur; ölüp dirilince de kapalı kalır
    /// (checkpoint binanın içinde).
    /// </summary>
    public class EntranceCollapse : MonoBehaviour
    {
        [SerializeField] CeilingGate gate;
        [SerializeField] Collider2D seal;
        [SerializeField] float triggerX;
        [Tooltip("Gila kepenge bu kadar yaklaşınca kepenk kalkar")]
        [SerializeField] float openRange = 2.6f;
        [Tooltip("Kepengin kalkacağı yükseklik: altı sarma kutusunun arkasına girer")]
        [SerializeField] float openHeight = 2.6f;
        [SerializeField] Font font;

        PlayerHealth player;
        bool opened, closed;

        void Awake()
        {
            if (seal != null)
                seal.enabled = false;
        }

        void Start()
        {
            if (gate == null)
                return;
            gate.SetOpenHeight(openHeight);
            gate.Snap(false); // başta kapalı
        }

        void Update()
        {
            if (closed)
                return;
            if (player == null)
                player = FindAnyObjectByType<PlayerHealth>();
            if (player == null || !player.IsAlive)
                return;
            Vector2 d = player.transform.position - transform.position;
            if (!opened && Mathf.Abs(d.x) <= openRange && Mathf.Abs(d.y) < 2f)
            {
                opened = true;
                if (gate != null)
                    gate.Open();
            }
            if (opened && player.transform.position.x >= triggerX)
            {
                closed = true;
                if (seal != null)
                    seal.enabled = true; // kepenk inerken altından geri kaçılmasın
                if (gate != null)
                    gate.Close();
                WorldMessage.Show(transform, 4.2f, "Kepenk indi! Geri dönüş yok...", font, 2.4f);
            }
        }
    }
}
