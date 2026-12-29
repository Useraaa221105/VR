using UnityEngine;
namespace Podz
{
    // One small shared pool. The game RNG, existing monster cues and the tavern mix are untouched.
    public static class DungeonFoley
    {
        static AudioSource[] pool;
        static AudioClip[] clips;
        static int next,stepCount,doorCount,chestCount;
        public static int Steps=>stepCount;
        public static int Doors=>doorCount;
        public static int Chests=>chestCount;
        public static Vector3 LastPosition{get;private set;}
        public static string LastClip{get;private set;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){pool=null;clips=null;next=stepCount=doorCount=chestCount=0;LastClip="";}
        static bool Ready()
        {
            if(Sfx.I==null)return false;
            if(pool!=null&&pool[0]!=null)return true;
            clips=new AudioClip[5];
            string[] names={"StepStone","StepEarth","StepWood","DoorHinge","ChestLatch"};
            for(int j=0;j<names.Length;j++)clips[j]=Resources.Load<AudioClip>("PodzDungeonAudio/Foley/"+names[j]);
            pool=new AudioSource[5];
            for(int j=0;j<pool.Length;j++){var g=new GameObject("DungeonFoley_"+j);g.transform.SetParent(Sfx.I.transform,false);var a=g.AddComponent<AudioSource>();a.playOnAwake=false;a.spatialBlend=1;a.rolloffMode=AudioRolloffMode.Logarithmic;a.minDistance=.85f;a.maxDistance=15f;a.dopplerLevel=0;pool[j]=a;var echo=g.AddComponent<AudioEchoFilter>();echo.delay=115;echo.decayRatio=.25f;echo.dryMix=1;echo.wetMix=.12f;}
            return true;
        }
        static bool Play(int clip, Vector3 position,float volume)
        {
            if(!Tools.InDungeon||DTime.Paused||Fader.I?.Busy==true||!Ready()||clips[clip]==null)return false;
            AudioSource a=null;
            for(int i=0;i<pool.Length;i++){var candidate=pool[(next+i)%pool.Length];if(!candidate.isPlaying){a=candidate;next=(next+i+1)%pool.Length;break;}}
            if(a==null)return false;
            a.transform.position=position;a.clip=clips[clip];a.volume=volume;a.pitch=1f;a.Play();
            LastPosition=position;LastClip=clips[clip].name;return true;
        }
        // A quiet spatial emitter in the fortress entrance, tied to the floor root.
        public static void InstallFortressWind(Transform root,Vector3 arrival)
        {
            if(root==null)return;
            var clip=Resources.Load<AudioClip>("PodzDungeonAudio/RuinsArchWind");
            if(clip==null||clip.channels!=1)return;
            var node=new GameObject("FortressWind");node.transform.SetParent(root,false);
            node.transform.position=arrival+Vector3.up*2.35f+Vector3.forward*3.2f;
            var a=node.AddComponent<AudioSource>();a.clip=clip;a.playOnAwake=false;a.loop=true;a.spatialBlend=1;a.rolloffMode=AudioRolloffMode.Linear;a.minDistance=1.5f;a.maxDistance=14f;a.dopplerLevel=0;a.priority=230;a.volume=.12f;a.Play();
        }
        public static void Step(Vector3 position,int surface,float speed)
        {if(Play(Mathf.Clamp(surface,0,2),position,Mathf.Lerp(.24f,.43f,Mathf.InverseLerp(.2f,3f,speed))))stepCount++;}
        public static void Door(Vector3 position){if(Play(3,position,.47f))doorCount++;}
        public static void Chest(Vector3 position){if(Play(4,position,.48f))chestCount++;}
    }
}
