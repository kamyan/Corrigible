using NUnit.Framework;

namespace Corrigible.Desk.Tests
{
    /// <summary>Telsiz kutusunun sırası (RadioQueue). Süreler varsayılan değerlerle.</summary>
    public sealed class RadioQueueTests
    {
        static RadioLine Line(RadioVoice voice, string text = "Nell, G6’ya geç.") => new RadioLine { Voice = voice, Head = "X   /   Y", Text = text };
        static RadioQueue New() => new RadioQueue(RadioQueue.Times.Default);
        static void Run(RadioQueue q, float seconds) { for (float t = 0; t < seconds; t += .02f) q.Step(.02f); }

        [Test] public void OrderReplacesAtOnceAndLeavesNoBacklog()
        {
            var q = New(); RadioLine last = null;
            for (int i = 0; i < 8; i++) { q.Say(last = Line(RadioVoice.Order, "Emir " + i)); Run(q, .1f); }
            Assert.AreSame(last, q.Shown);
            Run(q, 3); Assert.IsNull(q.Shown);
        }

        [Test] public void TeamWaitsForTheOrderToBeRead()
        {
            var q = New(); var order = Line(RadioVoice.Order); var team = Line(RadioVoice.Team);
            q.Say(order); Run(q, .3f); q.Say(team); Run(q, .3f); Assert.AreSame(order, q.Shown);
            Run(q, .4f); Assert.AreSame(team, q.Shown);
        }

        [Test] public void OrderCutsTheTeamAndDropsWaitingNews()
        {
            var q = New(); var order = Line(RadioVoice.Order); var next = Line(RadioVoice.Order);
            q.Say(order); q.Say(Line(RadioVoice.Team)); q.Say(next); Run(q, 1.2f); Assert.AreSame(next, q.Shown);
        }

        [Test] public void MachineStaysOpenWhileHeldThenTheTeamSpeaks()
        {
            var q = New(); var machine = Line(RadioVoice.Machine); var team = Line(RadioVoice.Team);
            q.Hold = true; q.Say(machine); Run(q, 5); Assert.AreSame(machine, q.Shown); Assert.AreEqual(1f, q.Alpha, .001f);
            q.Say(team); Run(q, 1); Assert.AreSame(machine, q.Shown);
            q.Hold = false; Run(q, .04f); Assert.AreSame(team, q.Shown);
        }

        [Test] public void MachineClosesAfterThePhaseWhenNobodySpeaks()
        {
            var q = New(); q.Hold = true; q.Say(Line(RadioVoice.Machine)); Run(q, 2); q.Hold = false; Run(q, .3f); Assert.IsNull(q.Shown);
        }

        [Test] public void OpenBoxDoesNotBlinkWhenTheLineChanges()
        {
            var q = New(); q.Say(Line(RadioVoice.Order)); Run(q, .5f); q.Say(Line(RadioVoice.Order, "İkinci")); q.Step(.02f); Assert.AreEqual(1f, q.Alpha, .001f);
        }

        [Test] public void HitArrivesLaterAndFlashesTheBar()
        {
            var q = New(); q.Hold = true; var line = Line(RadioVoice.Machine); q.Say(line); Run(q, .6f); Assert.AreEqual(0f, q.Flash, .001f);
            line.Hit = "−2"; q.Step(.02f); Assert.Greater(q.Flash, .8f); Assert.Greater(q.Talk, .8f);
        }

        [Test] public void NoAnswerKeepsTheWaveFlat()
        {
            var q = New(); var line = Line(RadioVoice.Team, "Cevap yok."); line.Silent = true; q.Say(line); Run(q, .2f); Assert.AreEqual(0f, q.Talk, .001f);
        }
    }
}
