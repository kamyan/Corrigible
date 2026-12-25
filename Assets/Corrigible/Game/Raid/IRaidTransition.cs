using System.Collections;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Baskına giriş/çıkış geçişi (Docs/UI_Siginak Aşama 7, Soru 5: yalnız ekleme kancası; Docs/UI_Rev6/SonSalter_BaskinGecisi). <see cref="RaidLauncher"/>
    /// kamerayı monitöre yaklaştırır; kanca varsa yaklaşmanın süresini verir ve yolu kendisi sürebilir. Ardından baskın sahnesi etkinleşmeden
    /// yüklenirken kanca kendi dizisini oynatır (<see cref="Run"/>, yüklemeyi bekler), sahne açılınca giriş geçişini (<see cref="Reveal"/>) ve
    /// kapanınca dönüşü oynatır. Kanca yoksa (eski görünüm) akış değişmez.
    /// </summary>
    public interface IRaidTransition
    {
        /// <summary>Kamera yaklaşmasının süresi (s); 0 = başlatıcının kendi süresi.</summary>
        float ApproachSeconds { get; }

        /// <summary>Yaklaşma başlıyor (görüntü son kısımda tam ekran katmana devredilir).</summary>
        void BeginApproach();

        /// <summary>
        /// Kamerayı monitöre kanca götürür (sığınak: geri çekil → CRT'ye dön → yaklaş); bitince kamera <paramref name="target"/>
        /// pozunda ve <paramref name="fieldOfView"/> açısındadır. null: başlatıcının düz yaklaşması.
        /// </summary>
        IEnumerator Approach(Transform target, float fieldOfView);

        /// <summary>
        /// Yaklaşmadan sonra, baskın sahnesi etkinleşmeden yüklenirken (<c>allowSceneActivation = false</c>): geçiş dizisi (HAT AÇILIYOR, atlanabilir).
        /// Kutuları yüklemeyi geçmez; yükleme bitip dizi sona erince döner, başlatıcı sahneyi o zaman etkinleştirir.
        /// </summary>
        IEnumerator Run(AsyncOperation load);

        /// <summary>
        /// <see cref="Run"/>'dan sonra bir kez: baskın sahnesi açıldı (ya da baskın yüklenmeden iptal edildi). Tahta açıldıysa giriş geçişini oynatır;
        /// açılmadıysa (sahne kendini kapattı, baskın iptal, tahta 2 sn'de gelmedi) katmanları söndürüp hemen döner.
        /// </summary>
        IEnumerator Reveal();

        /// <summary>
        /// Baskın sahnesi kapandı, kamera hâlâ monitörde (<paramref name="from"/>): kanca onu yaklaşmanın tersi yoldan
        /// başlangıç pozuna götürür; bitene kadar girdi kilitli kalır (<see cref="RaidLauncher.IsTransitioning"/>), sonra
        /// başlatıcı kamerayı ve kilitleri geri verir. null: kamera hemen yerine döner.
        /// </summary>
        IEnumerator Depart(Transform from, float fieldOfView);

        /// <summary>Baskın sahnesi kapandı, masa geri geldi: dönüş dizisi (bekletmez; <see cref="Depart"/> ile aynı anda başlar).</summary>
        IEnumerator Return();
    }
}
