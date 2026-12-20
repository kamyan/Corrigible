using System;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Tesis kurallarının nesneleri (Ek 5 · Ek5-G2a; tasarımın RULE'u, sk.js ve sk2.js): <see cref="RaidPieceLibrary.rules"/>. Boyu değişen
    /// dördünün (oluk, bant, havuz, bulut) malzemeleri, ağları <see cref="RaidRuleMesh"/>'ten; ötekiler prefab. Yerleri ve hâlleri
    /// <see cref="RaidRuleModels"/>'te. Boş alan: o nesne çizilmez. Ölçüler raid_tokens <c>ruleObjects</c>'ten (RaidRuleModelTests karşılaştırır).
    /// </summary>
    [Serializable]
    public sealed class RaidRuleParts
    {
        [Tooltip("Döküm oluğu (CAIRN): 0 uzun duvar, 1 uç duvar, 2 eriyik, 3 kenar demiri.")]
        public Material[] trough = Array.Empty<Material>();
        [Tooltip("Yürüyen yol (EDDY; savunmada durmuş hâli de): 0 kayış, 1 alüminyum eşik, 2 cam, 3 küpeşte, 4 uç tarağı.")]
        public Material[] belt = Array.Empty<Material>();
        [Tooltip("Su basmış bölme (QUORUM): 0 perçinli duvar, 1 taban, 2 su, 3 kenar.")]
        public Material[] pool = Array.Empty<Material>();
        [Tooltip("Söndürme bulutu (VERITY): dolu ve dağılırken.")]
        public Material cloud, cloudThin;
        [Tooltip("Bulutun üretecinin tohumu (ruleObjects.cloudSeed; tasarımın A9'u).")]
        [Min(1)] public int cloudSeed = 5;
        [Tooltip("Oluktaki kızgın bakım robotunun gövde inişi (ruleObjects.troughSinkU; tasarımın A3'ü).")]
        [Min(0)] public float troughSink = 0.1f;

        [Tooltip("CO₂ memesi (VERITY): tavandan iner, karesi boş kalır; levhası A ya da B.")]
        public RaidRuleObject nozzle;
        [Tooltip("Asansör durağı (SOLACE): kuyu, kapılar, kabin; göstergesi A ya da B.")]
        public RaidRuleObject lift;
        [Tooltip("Konteyner yerde (TESSEL).")]
        public RaidRuleObject container;
        [Tooltip("Konteyner vinçte, iniş yerinin üstünde (TESSEL; vinç turu).")]
        public RaidRuleObject containerHanging;
        [Tooltip("Asılı konteynerin zeminden yüksekliği (ruleObjects.containerHangU; tasarımın A1'i): inerken bu kadar iner.")]
        [Min(0)] public float containerHang = 1f;
        [Tooltip("Yanıp boşalan karenin kül izi (HEADWATER).")]
        public GameObject ash;
        [Tooltip("Çekirdeğin düşmüş hâli (Mars): kırılınca yerinde kalır.")]
        public GameObject coreFallen;
    }
}
