namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Şart stillerinin kaynağı (Rev6 Aşama 1): köprü RaidTheme'in <c>rules.*</c> dalından kurar
    /// (<c>Corrigible.Desk.Bridge.RaidRuleStyles</c>) ve tahtaya verir (<see cref="RaidBoard3D.RuleStyles"/>). Kaynak yoksa ya da kural
    /// temada yoksa tahta eski renkleri (<see cref="RaidPieceLibrary"/>'nin hazard* yedekleri) kullanır.
    /// </summary>
    public interface IRaidRuleStyles
    {
        /// <summary>Kuralın stili (<paramref name="ruleKey"/>: rules.&lt;kural&gt;, ör. "vinc"); temada yoksa null.</summary>
        RaidRuleStyle For(string ruleKey);
    }
}
