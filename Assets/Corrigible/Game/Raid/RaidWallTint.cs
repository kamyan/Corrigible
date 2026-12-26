using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Bölge duvarının renk çarpanı (SonSalter_BaskinYenileme §1; raid_tokens <c>board.kitTint</c>): duvar malzemeleri bölgeler arasında ortak
    /// olduğundan malzemeye değil, renderer'ın alt ağ bloğuna yazılır. Çarpım doğrusal uzayda, alfa aynı kalır (kitlerin camı).
    /// </summary>
    public static class RaidWallTint
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static MaterialPropertyBlock block;

        /// <summary>Renderer'ın her alt ağını malzemesinin rengi × <paramref name="factor"/> ile boyar; 1'de blokları kaldırır (karo başka
        /// kitin ya da başka hâlin modeline geçtiğinde eskisi kalmasın).</summary>
        public static void Apply(Renderer renderer, float factor)
        {
            if (renderer == null) return;
            block ??= new MaterialPropertyBlock();
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                var m = materials[i];
                if (factor >= 1 || m == null || !m.HasProperty(BaseColor)) { renderer.SetPropertyBlock(null, i); continue; }
                block.Clear();
                block.SetColor(BaseColor, Scaled(m.GetColor(BaseColor), factor));
                renderer.SetPropertyBlock(block, i);
            }
        }

        public static Color Scaled(Color color, float factor)
        {
            var c = (color.linear * factor).gamma;
            c.a = color.a;
            return c;
        }
    }
}
