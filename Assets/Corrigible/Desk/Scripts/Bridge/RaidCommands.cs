using UnityEngine;
namespace Corrigible.Desk.Bridge
{
    public class RaidCommands : MonoBehaviour, IRaidCommands
    {
        [SerializeField] RaidDataSource source;
        public void SelectUnit(char letter)=>source.Select(letter);
        public void ClearSelection()=>source.ClearSelection();
        public void HoverTile(Vector2Int tile)=>source.Hover(tile);
        public void ClearHover()=>source.ClearHover();
        public void MoveSelectedTo(Vector2Int tile)=>source.Move(tile);
        public void ArmAbility()=>source.Arm();
        public void UseAbilityOn(Vector2Int tile)=>source.Use(tile);
        public void Undo()=>source.Undo();public void EndTurn()=>source.EndTurn();
        public void CancelPending()=>source.Cancel();public void SpeedUpMachines(bool on)=>source.Speed(on);
        public void RequestRetreat()=>source.Retreat();public void ToggleLog()=>source.Panel("log");
        public void ToggleRules()=>source.Panel("rules");public void TurnRules(bool room)=>source.TurnRules(room);public void ContinueToReport()=>source.Continue();
        public void ArmAction()=>source.ArmAction();public void ChooseAction(int index)=>source.ChooseAction(index);
        public void SelectUnitId(int id)=>source.SelectId(id,true);
        public void SelectNextUnit()=>source.SelectNext();
        public void ArmGear()=>source.ArmGear();public void ChooseGear(int index)=>source.ChooseGear(index);
        public void ChooseAbility(int index)=>source.ChooseAbility(index);
        public void EnterGate()=>source.EnterGate();
        public bool IntroPlaying=>Corrigible.Game.Raid.RaidIntro.Playing;
    }
}
