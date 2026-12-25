using System;
using System.Collections.Generic;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Geçişte çizilen tahtanın sade verisi. Core'u bilmez: köprü (Bridge) baskının gerçek durumundan bir kez doldurur.
    /// Kareler oyunun koordinatıyla (x sütun, y satır).
    /// </summary>
    public sealed class CrtBoardData
    {
        /// <summary>Duvar: kutu, üstünde tek çizgi · Nesne: kutu, üstünde halka · Kasa: alçak kutu, halka · Direk: anten gibi ince nesne ·
        /// İstasyon: nokta ve iki yay.</summary>
        public enum Shape { Wall, Block, Crate, Station }

        /// <summary>Eşya. At: 0 duvarlarla birlikte yükselir (çizelge saati); 0'dan büyükse o anda (gerçek saniye) belirir ve dikkat halkası
        /// açılır: istasyonlar ve görevin hedefi (kasa, sunucu, çekirdek), satırları yazılınca.</summary>
        public struct Item { public Shape Shape; public int X, Y; public float At; }

        /// <summary>Kişi ya da makine. At: belirdiği an (geçişin gerçek saniyesi, <see cref="CrtRevealSchedule"/>).</summary>
        public struct Token { public int X, Y; public bool Machine; public string Letter; public float At; }

        /// <summary>Makinenin niyeti: makineden hedefine. At: makinenin belirdiği an, hedefi sonra belirecek bir istasyonsa onun anı (çizgi
        /// <see cref="CrtRevealTimeline.AimLag"/> sonra uzar).</summary>
        public struct Intent { public int FromX, FromY, ToX, ToY; public float At; }

        /// <summary>Satırı olmayan istasyonun belirme anı (fragmandaki an); satırı yazılınca belirenler <see cref="AppearTime"/>'da çizilir.</summary>
        public const float StationsDefault = 1.583f, AppearTime = 0.333f;

        public readonly List<Item> Items = new List<Item>();
        public readonly List<Token> Tokens = new List<Token>();
        public readonly List<Intent> Intents = new List<Intent>();

        /// <summary>Giriş kapısının iki ayağı (kare biriminde): uçtaki geçit karelerinin merkezinden kenar boyunca 0,4 öteye, dışarı doğru 0,44.
        /// Geçit <c>B.Exits</c>; sahnede kapı modeli yoksa (savunma) null.</summary>
        public (Vector2 A, Vector2 B)? Gate;

        /// <summary>(sütun, satır, yükseklik) → baskın kamerasındaki yer, 1920 × 1080 px, y aşağı. Canlı kameradan:
        /// <c>WorldToScreenPoint(RaidBoard3D.W(x, y) + Vector3.up * h)</c>.</summary>
        public Func<float, float, float, Vector2> Project;

        /// <summary>HAT AÇILIYOR'un pişmiş ızgarası (tokens_sade.json › raid.camera): yarım kare ve merkez, camın bombesi hesaplı; yükseklik birimi (px).
        /// 16:9'dan yüksek ekranda eski katman yüksekliğe göre ölçeklenir: köprü üçünü aynı oranla büyütür (<see cref="ScaleOld"/>).</summary>
        public Vector2 OldHalfTile = new Vector2(94.3f, 54.1f), OldCenter = new Vector2(960, 528);
        public float OldRise = 81.25f;

        /// <summary>Eski ızgarayı ekran ortasının (960, 540) çevresinde <paramref name="factor"/> kat büyütür.</summary>
        public void ScaleOld(float factor)
        {
            OldHalfTile *= factor;
            OldRise *= factor;
            OldCenter = new Vector2(960, 540) + (OldCenter - new Vector2(960, 540)) * factor;
        }
    }
}
