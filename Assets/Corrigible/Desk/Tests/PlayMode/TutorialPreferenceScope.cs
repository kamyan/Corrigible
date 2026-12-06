using System;
using Corrigible.Desk.Bridge;
using UnityEngine;
namespace Corrigible.Desk.Tests
{
    /// <summary>
    /// Testin rehber tercihleri kullanıcıya sızmaz; normal pano testlerinde rehber kapalıdır. Eski ve kartlı rehberin altı anahtarı
    /// (<c>Rev3CaptureSet.TutorialPrefsScope</c>'un listesi: TutorialDone, PlanningTutorialDone, Seed, Step, StepId, FirstNotes) kurulmadan
    /// önceki hâline döner (Ek 4 · E2 adım 6 düzeltmesi: önceden yalnız üçü geri yükleniyordu, StepId ve FirstNotes test koşusundan sonra
    /// kalıyordu). İlerleme anahtarları test başında silinir (devam yok).
    /// </summary>
    public sealed class TutorialPreferenceScope:IDisposable
    {
        // Anahtar ve türü (true: int, false: dizgi); PlayerPrefs türü saklar, aynı türle geri yazılır
        static readonly (string key,bool isInt)[] Keys=
        {
            (SiginakTutorial.DoneKey,true),(SiginakTutorial.PlanningDoneKey,true),(SiginakTutorial.PlanningSeedKey,false),
            (SiginakTutorial.PlanningStepKey,true),(SiginakTutorial.PlanningStepIdKey,false),(SiginakTutorial.FirstNotesKey,false),
        };
        readonly bool[] had=new bool[Keys.Length];
        readonly int[] ints=new int[Keys.Length];
        readonly string[] texts=new string[Keys.Length];

        public TutorialPreferenceScope(bool enabled=false)
        {
            for(int i=0;i<Keys.Length;i++)
            {
                had[i]=PlayerPrefs.HasKey(Keys[i].key);
                if(Keys[i].isInt)ints[i]=PlayerPrefs.GetInt(Keys[i].key);else texts[i]=PlayerPrefs.GetString(Keys[i].key);
            }
            PlayerPrefs.SetInt(SiginakTutorial.PlanningDoneKey,enabled?0:1);
            PlayerPrefs.DeleteKey(SiginakTutorial.PlanningStepKey);PlayerPrefs.DeleteKey(SiginakTutorial.PlanningSeedKey);
            PlayerPrefs.DeleteKey(SiginakTutorial.PlanningStepIdKey);PlayerPrefs.DeleteKey(SiginakTutorial.FirstNotesKey);
        }

        public void Dispose()
        {
            for(int i=0;i<Keys.Length;i++)
            {
                string k=Keys[i].key;
                if(!had[i])PlayerPrefs.DeleteKey(k);
                else if(Keys[i].isInt)PlayerPrefs.SetInt(k,ints[i]);
                else PlayerPrefs.SetString(k,texts[i]);
            }
            PlayerPrefs.Save();
        }
    }
}
