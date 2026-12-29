using System.Collections;
using UnityEngine;
namespace Podz
{
    // An isolated lesson in the existing cave entrance. Nothing is awarded to either saved mode.
    public sealed class TrainingLesson:MonoBehaviour
    {
        public static TrainingLesson I{get;private set;}
        public int Step{get;private set;}=-1;
        public bool Ready=>Step>=0;
        Vector3 start,look;Tool held;
        int lootBefore;
        bool walked,turned,openedBag,openedPause,completionPending;
        float remindAt;
        string message="";
        IEnumerator Start()
        {
            I=this;
            if(!GameMenu.TrainingMode){Destroy(this);yield break;}
            while(PlayerRig.I==null||DungeonManager.I==null||Fader.I?.Busy==true)yield return null;
            Guide.I?.Tutorial.Skip();
            DungeonManager.I.Enter(1);
            while(!DungeonManager.I.InDungeon||Fader.I?.Busy==true)yield return null;
            var p=PlayerRig.I;start=p.Feet;look=Vector3.ProjectOnPlane(p.HeadForward,Vector3.up).normalized;
            Step=0;Say("1/6. Пройди несколько шагов и повернись.");
        }
        void Say(string text){message=text;remindAt=Time.unscaledTime+3.5f;Hints.Show("ТРЕНИРОВКА: "+text,HintPri.Tutorial,5f);}
        void Update()
        {
            var p=PlayerRig.I;if(!GameMenu.TrainingMode||p==null||Step<0||Fader.I?.Busy==true)return;
            if(DungeonManager.I?.InDungeon!=true||DungeonManager.I.Level!=1)return;
            if(completionPending&&!HudPanel.ModalOpen){completionPending=false;Say("Готово! Вернись в главное меню через паузу. Прогресс не сохранён.");}
            if(Time.unscaledTime>remindAt&&!HudPanel.ModalOpen&&Step<6){remindAt=Time.unscaledTime+3.5f;Hints.Show("ТРЕНИРОВКА: "+message,HintPri.Tutorial,4f);}
            switch(Step)
            {
                case 0:
                    walked|=Vector3.ProjectOnPlane(p.Feet-start,Vector3.up).magnitude>.65f;
                    turned|=Vector3.Angle(look,Vector3.ProjectOnPlane(p.HeadForward,Vector3.up))>18f;
                    if(walked&&turned){Step=1;Say(p.IsXR?"2/6. Возьми инструмент с пояса Grip или через X.":"2/6. Возьми лопатку или сачок (1/2).");}break;
                case 1:
                    held=p.Left.HeldTool??p.Right.HeldTool;
                    if(held!=null){Step=2;Say(p.IsXR?"3/6. Верни предмет на пояс или выбери «Убрать» в X.":"3/6. Верни инструмент клавишей 0.");}break;
                case 2:
                    if(held!=null&&held.IsHome)
                    {
                        Step=3;lootBefore=Inventory.Backpack.Total;
                        Vector3 f=Vector3.ProjectOnPlane(p.HeadForward,Vector3.up).normalized;
                        if(f.sqrMagnitude<.01f)f=p.transform.forward;
                        DungeonLoot.Create(ItemId.SlimeJelly,1,DungeonManager.I.WorldRoot,p.Feet+f*.65f+Vector3.up*.16f);
                        Say(p.IsXR?"4/6. Возьми учебную добычу и поднеси к мешочку.":"4/6. Подними учебную добычу (E).");
                    }break;
                case 3:
                    if(Inventory.Backpack.Total>lootBefore){Step=4;Elixirs.Count=1;p.Health.PrepareTrainingHeal();Say(p.IsXR?"5/6. Возьми флакон с пояса, курок: выпить. Или B.":"5/6. Нажми 6 и ЛКМ для лечения.");}break;
                case 4:
                    if(Elixirs.Count==0&&p.Health.HP>=PlayerHealth.Max){Step=5;Say(p.IsXR?"6/6. A: мешочек, снова A закрыть; удержание A: пауза.":"6/6. I: мешочек, F2: пауза.");}break;
                case 5:
                    openedBag|=BackpackView.Open;openedPause|=GameMenu.PauseOpen;
                    if(openedBag&&openedPause){Step=6;completionPending=true;GameMenu.NotifyTrainingComplete();}break;
            }
        }
        void OnDestroy(){if(I==this)I=null;}
    }
}
