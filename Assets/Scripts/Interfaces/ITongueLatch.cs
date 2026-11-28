using UnityEngine;

namespace DesertGecko.Core
{
    /// <summary>
    /// Dilin yapışıp çekiştirdiği hedef (sandığın kilidi, şalterin kolu). Dil değip işleyince TongueAttack dili
    /// <see cref="LockPoint"/>'e uzatır, <see cref="TeaseDuration"/> boyunca orada tutup çekiştirir; nokta hareket
    /// ederse (inen kol) dil onu izler.
    /// </summary>
    public interface ITongueLatch
    {
        /// <summary>Dilin ucunun yapıştığı dünya noktası; her kare yeniden okunur.</summary>
        Vector2 LockPoint { get; }

        /// <summary>Dilin yapışık kalacağı süre (sn).</summary>
        float TeaseDuration { get; }
    }
}
