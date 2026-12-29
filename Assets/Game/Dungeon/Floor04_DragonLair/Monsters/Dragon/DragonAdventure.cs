using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;
using UnityEngine.Rendering;

namespace Podz
{
    [Serializable]
    public sealed class AdventureStats
    {
        public float active, dragonTotal, winningTime, best;
        public int floors, deaths, collected, spoiled, attempts, victories, income, expenses, dishes, orders;
        public int[] hunts = new int[7];
        public void Hunt(MonsterKind kind)
        {
            if(hunts==null || hunts.Length<7)Array.Resize(ref hunts,7);
            hunts[(int)kind]++;
        }
    }

    public sealed class DragonAdventure : MonoBehaviour
    {
        [Serializable]
        sealed class EndingText
        {
            public string[] story;
            public string credits;
        }

        public static DragonAdventure I { get; private set; }
        static AdventureStats Stats
        {
            get
            {
                var flow=GameFlow.I;
                if(flow==null || flow.Save==null || flow.TavernPreview)return null;
                if(flow.Save.adventure==null)flow.Save.adventure=new AdventureStats();
                return flow.Save.adventure;
            }
        }

        float fightSeconds, checkpoint;
        bool fighting, deathPanel;
        int deathFloor;
        public bool DeathOpen => deathPanel && panel != null;
        int confirmed = -1;
        Transform panel;
        TextMesh warning;
        readonly List<GameObject> hiddenHud=new List<GameObject>();
        EndingText copy;
        Material storyImage;
        VideoPlayer storyVideo;
        RenderTexture storyTarget;
        TextMesh storyVideoHint;
        bool storyVideoRunning, storyVideoFinished;
        float storyGazeTime, storyAwayTime;
        readonly List<Renderer> storyNearOccluders=new List<Renderer>();
        readonly HashSet<Renderer> storyPackOccluders=new HashSet<Renderer>();
        BackpackView storyBackpack;
        Transform storyPackVisual;
        readonly List<Renderer> storySuppressed=new List<Renderer>();
        readonly Stack<Camera> storyRenderStack=new Stack<Camera>();
        readonly HashSet<Renderer> storyClipCandidates=new HashSet<Renderer>();
        readonly HashSet<Tool> storySeenTools=new HashSet<Tool>();
        readonly Dictionary<Renderer,Tool> storyToolParts=new Dictionary<Renderer,Tool>();
        readonly Plane[] storyClipMono=new Plane[6], storyClipLeft=new Plane[6], storyClipRight=new Plane[6];
        bool storyVisibilitySubscribed;
        readonly Color buttonColor=new Color(.13f,.29f,.30f);

        void Awake()
        {
            I=this;
            var text=Resources.Load<TextAsset>("DragonEndingText");
            if(text!=null)copy=JsonUtility.FromJson<EndingText>(text.text);
            GameEvents.DragonVictory+=Win;
            GameEvents.MonsterDied+=MonsterResult;
            GameEvents.LootGained+=Loot;
        }

        void OnEnable()
        {
            if(storyVideo!=null)BindStoryVisibility();
        }
        void OnDisable(){ReleaseStoryVisibility();}

        void OnDestroy()
        {
            GameEvents.DragonVictory-=Win;
            GameEvents.MonsterDied-=MonsterResult;
            GameEvents.LootGained-=Loot;
            RestoreHud();
            StopStoryVideo();
            if(I==this)I=null;
        }

        void Update()
        {
            var stats=Stats;
            if(stats==null || DTime.Paused || !(Application.isFocused || Application.isBatchMode))return;
            if(!panel && (Fader.I==null || !Fader.I.Busy))
            {
                stats.active+=DTime.Delta;
                if(fighting){fightSeconds+=DTime.Delta;stats.dragonTotal+=DTime.Delta;}
            }
            if(Time.unscaledTime<checkpoint)return;
            checkpoint=Time.unscaledTime+45;
            GameFlow.I.SaveNow();
        }

        void OnApplicationPause(bool paused)
        {
            if(!paused)return;
            storyGazeTime=0f;
            PauseStoryPlayback();
            if(Stats!=null)GameFlow.I.SaveNow();
        }

        void OnApplicationFocus(bool focused)
        {
            if(focused)return;
            storyGazeTime=0f;
            PauseStoryPlayback();
        }
        void OnApplicationQuit(){if(Stats!=null)GameFlow.I.SaveNow();}
        public void Visit(int level){var s=Stats;if(s!=null)s.floors|=1<<(level-1);}
        public void EndVisit(){fighting=false;fightSeconds=0;Close();}
        public void BeginDragonAttempt()
        {
            if(fighting || PlayerRig.I?.Health == null || PlayerRig.I.Health.IsDead)return;
            var s=Stats;
            if(s==null)return;
            fighting=true;fightSeconds=0;s.attempts++;
        }
        public void RecordDeath()
        {
            var s=Stats;
            if(s!=null)s.deaths++;
            fighting=false;
            GameFlow.I?.SaveNow();
        }
        static void MonsterResult(Monster monster,DeathReason reason)
        {
            var s=Stats;if(s==null)return;
            if(reason==DeathReason.Captured || reason==DeathReason.DragonDefeated)s.Hunt(monster.Kind);
            if(reason==DeathReason.Ruined)s.spoiled++;
        }
        static void Loot(ItemId item,int count){var s=Stats;if(s!=null && item!=ItemId.DragonScale)s.collected+=count;}
        public static void Money(int delta){var s=Stats;if(s==null)return;if(delta>0)s.income+=delta;else s.expenses-=delta;}
        public static void Spoil(int count){var s=Stats;if(s!=null)s.spoiled+=count;}
        public static void Dish(){var s=Stats;if(s!=null)s.dishes++;}
        public static void Order(){var s=Stats;if(s!=null)s.orders++;}

        void Win(Dragon dragon)
        {
            var s=Stats;
            if(s!=null)
            {
                s.victories++;
                if(fighting)
                {
                    s.winningTime=fightSeconds;
                    if(s.best<=0 || fightSeconds<s.best)s.best=fightSeconds;
                }
                fighting=false;
                GameFlow.I.SaveNow();
            }
            deathPanel=false;
            ShowStory(0);
        }

        void RestoreHud()
        {
            foreach(var element in hiddenHud)if(element!=null)element.SetActive(true);
            hiddenHud.Clear();
        }
        void HideHud(PlayerRig rig)
        {
            void Hide(Component component)
            {
                if(component==null || !component.gameObject.activeSelf || component.gameObject==rig.Cam.gameObject)return;
                hiddenHud.Add(component.gameObject);
                component.gameObject.SetActive(false);
            }
            Hide(rig.Cam.GetComponentInChildren<HudPanel>());
            Hide(rig.Cam.GetComponentInChildren<Hotbar>());
            Hints.Clear();
        }
        void Close()
        {
            StopStoryVideo();
            RestoreHud();
            if(panel!=null){panel.gameObject.SetActive(false);Destroy(panel.gameObject);}
            panel=null;warning=null;confirmed=-1;
        }

        static readonly float[] panelTurns={0,30,-30,60,-60,90,-90,125,-125,180};
        readonly RaycastHit[] panelHits=new RaycastHit[16];
        Vector3 FindPanelDirection(PlayerRig rig,DungeonManager dungeon,Vector3 forward)
        {
            var dragon=dungeon.WorldRoot.GetComponentInChildren<Dragon>();
            var dragonVisuals=dragon!=null?dragon.GetComponentsInChildren<MeshRenderer>():Array.Empty<MeshRenderer>();
            foreach(float turn in panelTurns){
                var direction=Quaternion.AngleAxis(turn,Vector3.up)*forward;
                var side=Vector3.Cross(Vector3.up,direction);
                bool clear=true;
                for(int row=-1;row<=1 && clear;row++)
                    for(int column=-1;column<=1 && clear;column++){
                        var delta=direction*.75f+side*(column*.50f)+Vector3.up*(row*.38f-.10f);
                        var ray=new Ray(rig.HeadPos,delta.normalized);
                        int hits=Physics.RaycastNonAlloc(ray,panelHits,delta.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                        if(hits==panelHits.Length){clear=false;break;}
                        for(int i=0;i<hits;i++){
                            if(panelHits[i].transform.IsChildOf(rig.transform))continue;
                            clear=false;break;
                        }
                        if(!clear)break;
                        foreach(var visual in dragonVisuals)
                        {
                            if(!visual.enabled || visual.name.Contains("Body") && visual.transform.GetComponent<HitZone>()!=null)continue;
                            if(visual.bounds.IntersectRay(ray,out float distance) && distance<delta.magnitude){clear=false;break;}
                        }
                    }
                if(clear)return direction;
            }
            return dragon!=null && Vector3.Dot(dragon.transform.position-rig.HeadPos,forward)>0?-forward:forward;
        }

        void Open(string title,string body)
        {
            Close();
            var rig=PlayerRig.I;
            var dungeon=DungeonManager.I;
            if(rig==null || dungeon==null || dungeon.WorldRoot==null)return;
            var forward=Vector3.ProjectOnPlane(rig.Cam.transform.forward,Vector3.up).normalized;
            if(forward.sqrMagnitude<.1f)forward=Vector3.forward;
            var direction=FindPanelDirection(rig,dungeon,forward);
            var root=new GameObject("DragonEndingPanel");
            panel=root.transform;panel.SetParent(dungeon.WorldRoot,true);
            panel.SetPositionAndRotation(rig.HeadPos+direction*.74f+Vector3.down*.10f,Quaternion.LookRotation(direction));
            panel.localScale=Vector3.one*.81f;
            HideHud(rig);
            if(Vector3.Dot(direction,forward)<.9f)Hints.Show("Повернись к итоговой панели",HintPri.Action,3);
            Prim.Cube("Фон", panel, new Vector3(0,0,.05f),new Vector3(1.48f,1.12f,.045f),new Color(.045f,.085f,.10f),false);
            Prim.Text(panel,new Vector3(0,.475f,-.015f),title,.061f,new Color(1,.79f,.39f));
            Prim.Text(panel,new Vector3(-.65f,.394f,-.018f),body,.037f,Color.white,TextAnchor.UpperLeft);
        }

        Pressable Button(string title,float x,float y,Action action,float width=.64f)
        {
            return Pressable.Create(title,panel,new Vector3(x,y,-.01f),buttonColor,action,new Vector3(width,.085f,.06f),.034f);
        }

        void ShowStory(int index)
        {
            var pages=copy?.story;
            if(pages==null || index>=pages.Length){ShowResults();return;}
            Open("Легенда подземелья",pages[index]);
            if(panel==null)return;
            if(index==0) CreateStoryCard();
            Button("Далее",-.36f,-.42f,()=>ShowStory(index+1));
            Button("Пропустить",.36f,-.42f,ShowResults);
        }

        void CreateStoryCard()
        {
            var poster=Resources.Load<Texture2D>("DragonEndingPoster");
            var clip=Resources.Load<VideoClip>("DragonEndingCinematic");
            var shader=Shader.Find("Universal Render Pipeline/Unlit");
            if(shader==null || (poster==null && clip==null))return;

            var card=GameObject.CreatePrimitive(PrimitiveType.Quad);
            card.name="Последний удар — ролик";
            var collider=card.GetComponent<Collider>();
            collider.enabled=false;
            Destroy(collider);
            card.transform.SetParent(panel,false);
            card.transform.localPosition=new Vector3(0,-.056f,.004f);
            card.transform.localScale=new Vector3(.96f,.54f,1f);
            storyImage=new Material(shader);
            storyImage.SetTexture("_BaseMap",poster!=null?poster:Texture2D.blackTexture);
            card.GetComponent<MeshRenderer>().sharedMaterial=storyImage;

            // Keep the poster visible until the decoder has actually delivered a frame.
            if(clip==null || clip.width==0 || clip.height==0)return;
            storyTarget=new RenderTexture((int)clip.width,(int)clip.height,0,RenderTextureFormat.ARGB32);
            storyTarget.name="Dragon epilogue video";
            storyTarget.wrapMode=TextureWrapMode.Clamp;
            if(!storyTarget.Create())
            {
                Destroy(storyTarget);
                storyTarget=null;
                return;
            }

            storyVideo=card.AddComponent<VideoPlayer>();
            storyVideo.playOnAwake=false;
            storyVideo.source=VideoSource.VideoClip;
            storyVideo.clip=clip;
            storyVideo.renderMode=VideoRenderMode.RenderTexture;
            storyVideo.targetTexture=storyTarget;
            storyVideo.audioOutputMode=VideoAudioOutputMode.None;
            if(clip.audioTrackCount>0)
            {
                var sound=card.AddComponent<AudioSource>();
                sound.playOnAwake=false;
                sound.spatialBlend=0f;
                storyVideo.audioOutputMode=VideoAudioOutputMode.AudioSource;
                storyVideo.controlledAudioTrackCount=1;
                storyVideo.EnableAudioTrack(0,true);
                storyVideo.SetTargetAudioSource(0,sound);
            }
            storyVideo.isLooping=false;
            storyVideo.waitForFirstFrame=true;
            storyVideo.sendFrameReadyEvents=true;
            storyVideo.frameReady+=StoryVideoFrameReady;
            storyVideo.errorReceived+=StoryVideoError;
            storyVideo.loopPointReached+=StoryVideoEnded;
            storyVideoHint=Prim.Text(panel,new Vector3(0,-.365f,-.020f),
                "Посмотри на экран, чтобы начать",.027f,new Color(.64f,.92f,.84f));
            BindStoryVisibility();
            storyVideo.Prepare();
        }

        void BindStoryVisibility()
        {
            if(storyVisibilitySubscribed)return;
            var rig=PlayerRig.I;
            var world=DungeonManager.I?.WorldRoot;
            if(rig==null || world==null || panel==null || panel.parent!=world)return;
            var dragon=world.GetComponentInChildren<Dragon>();
            if(dragon==null || !dragon.Victory || !dragon.Dead)return;

            // Limit the presentation exception to the confirmed close occluders.
            // Neither the statue nor the equipment is removed or otherwise changed.
            var bones=dragon.GetComponentInChildren<ModelPlaytestBones>(true);
            if(bones!=null && bones.Skull!=null)
                foreach(var part in bones.Skull.GetComponentsInChildren<MeshRenderer>(true))
                    if(part.name=="Batched surface" && part.sharedMaterial!=null &&
                        part.sharedMaterial.name=="Dragon Stone")storyNearOccluders.Add(part);
            if(rig.Avatar!=null)
                foreach(var part in rig.Avatar.GetComponentsInChildren<MeshRenderer>(true))
                    if(part.name=="Сложенный ворот экспедиционного плаща")storyNearOccluders.Add(part);
            // AttachBackpack moves this one model under the actual bag, not the avatar.
            // Never include the inventory list, the bag's collider or an unrelated item.
            var packVisual=rig.Avatar!=null?rig.Avatar.packVisual:null;
            var bag=BackpackView.I;
            if(packVisual!=null && bag!=null && packVisual.parent==bag.transform &&
                bag.transform.IsChildOf(rig.transform))
            {
                storyBackpack=bag;
                storyPackVisual=packVisual;
                foreach(var part in packVisual.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if(storyPackOccluders.Add(part))storyNearOccluders.Add(part);
                    // Same-frame ablation found these two narrow pieces between legacy sample rays.
                    // Keep the existing worn-pack gate and add the exact video quadrilateral.
                    string material=part.sharedMaterial!=null?part.sharedMaterial.name:"";
                    if(part.transform.parent==packVisual &&
                        ((part.name=="Ремешок турпохода" && material=="Scuffed russet edging") ||
                         (part.name=="Пряжка рюкзака" && material=="Tarnished brass")))
                        storyClipCandidates.Add(part);
                }
            }
            if(rig.Avatar!=null)
            {
                AddStoryArm(rig.Avatar.left);
                AddStoryArm(rig.Avatar.right);
            }
            AddStoryHandProxy(rig.Left);
            AddStoryHandProxy(rig.Right);
            foreach(var tool in rig.Tools.Values)AddStoryTool(tool);
            if(storyNearOccluders.Count==0)return;
            RenderPipelineManager.beginCameraRendering+=BeforeStoryCamera;
            RenderPipelineManager.endCameraRendering+=AfterStoryCamera;
            storyVisibilitySubscribed=true;
        }

        void AddStoryArm(HunterAvatar.Hand arm)
        {
            if(arm==null)return;
            AddStoryArt(arm.upper,null);
            AddStoryArt(arm.elbow,null);
            AddStoryArt(arm.lower,null);
            AddStoryArt(arm.wrist,null);
        }

        void AddStoryHandProxy(HandController hand)
        {
            // Generated fallback only; do not enumerate a controller's grabbed items,
            // interaction cues, pose drivers or gameplay children.
            var proxy=hand!=null?hand.transform.Find("HandVis"):null;
            var renderer=proxy!=null?proxy.GetComponent<Renderer>():null;
            if(renderer!=null && storyClipCandidates.Add(renderer))storyNearOccluders.Add(renderer);
        }

        void AddStoryTool(Tool tool)
        {
            if(tool==null || !storySeenTools.Add(tool))return;
            AddStoryArt(tool.transform,tool);
        }

        void AddStoryArt(Transform root,Tool tool)
        {
            if(root==null)return;
            foreach(var part in root.GetComponentsInChildren<Renderer>(true))
            {
                if(!(part is MeshRenderer) && !(part is SkinnedMeshRenderer))continue;
                if(storyClipCandidates.Add(part))storyNearOccluders.Add(part);
                if(tool!=null)storyToolParts[part]=tool;
            }
        }

        static bool StoryCarriesTool(PlayerRig rig,Tool tool,Renderer part)
        {
            if(tool==null || !part.transform.IsChildOf(tool.transform))return false;
            if(tool.IsHome && tool.Home.IsChildOf(rig.transform))return true;
            return (rig.Left!=null && tool.Holder==rig.Left && rig.Left.HeldTool==tool) ||
                (rig.Right!=null && tool.Holder==rig.Right && rig.Right.HeldTool==tool);
        }

        static Plane StorySide(Vector3 eye,Vector3 a,Vector3 b,Vector3 inside)
        {
            var plane=new Plane(eye,a,b);
            if(!plane.GetSide(inside))plane.Flip();
            return plane;
        }

        static void SetStoryClipPlanes(Plane[] planes,Camera camera,Transform card,Vector3 eye)
        {
            // These are the actual Quad's four projected sides, not sparse test rays.
            // Truncate at the camera near plane and just in front of the video surface.
            var a=card.TransformPoint(new Vector3(-.5f,-.5f,0));
            var b=card.TransformPoint(new Vector3(.5f,-.5f,0));
            var c=card.TransformPoint(new Vector3(.5f,.5f,0));
            var d=card.TransformPoint(new Vector3(-.5f,.5f,0));
            var inside=(eye+card.position)*.5f;
            planes[0]=StorySide(eye,a,b,inside);
            planes[1]=StorySide(eye,b,c,inside);
            planes[2]=StorySide(eye,c,d,inside);
            planes[3]=StorySide(eye,d,a,inside);
            var forward=camera.transform.forward;
            planes[4]=new Plane(forward,eye+forward*(camera.nearClipPlane+.001f));
            planes[5]=new Plane(-card.forward,card.position-card.forward*.008f);
        }

        void BeforeStoryCamera(ScriptableRenderContext context,Camera camera)
        {
            RestoreStoryOccluders();
            storyRenderStack.Push(camera);
            SuppressStoryOccluders(camera);
        }

        void AfterStoryCamera(ScriptableRenderContext context,Camera camera)
        {
            RestoreStoryOccluders();
            if(storyRenderStack.Count==0)return;
            if(storyRenderStack.Peek()!=camera){storyRenderStack.Clear();return;}
            storyRenderStack.Pop();
            if(storyRenderStack.Count>0)SuppressStoryOccluders(storyRenderStack.Peek());
        }

        void SuppressStoryOccluders(Camera camera)
        {
            var rig=PlayerRig.I;
            if(camera==null || rig==null || camera!=rig.Cam || (rig.IsXR && !rig.HasValidHeadPose) ||
                storyVideo==null || panel==null || !panel.gameObject.activeInHierarchy)return;
            var card=storyVideo.transform;
            var view=camera.WorldToViewportPoint(card.position);
            if(Vector3.Dot(card.forward,card.position-camera.transform.position)<=.03f ||
                view.z<=camera.nearClipPlane || view.z>1.3f ||
                view.x<=.10f || view.x>=.90f || view.y<=.10f || view.y>=.90f)return;

            // Held equipment can legitimately change after the page opens. Learn only
            // Tool components directly held by this rig; dropped/world actors are excluded below.
            if(rig.Left!=null)AddStoryTool(rig.Left.HeldTool);
            if(rig.Right!=null)AddStoryTool(rig.Right.HeldTool);
            SetStoryClipPlanes(storyClipMono,camera,card,camera.transform.position);
            bool stereo=camera.stereoEnabled;
            if(stereo)
            {
                SetStoryClipPlanes(storyClipLeft,camera,card,
                    camera.GetStereoViewMatrix(Camera.StereoscopicEye.Left).inverse.MultiplyPoint3x4(Vector3.zero));
                SetStoryClipPlanes(storyClipRight,camera,card,
                    camera.GetStereoViewMatrix(Camera.StereoscopicEye.Right).inverse.MultiplyPoint3x4(Vector3.zero));
            }

            bool packWorn=storyBackpack!=null && storyBackpack==BackpackView.I && !storyBackpack.IsHeld &&
                storyPackVisual!=null && rig.Avatar!=null && rig.Avatar.packVisual==storyPackVisual &&
                storyPackVisual.parent==storyBackpack.transform && storyBackpack.transform.IsChildOf(rig.transform);
            foreach(var part in storyNearOccluders)
            {
                if(part==null || !part.enabled || part.forceRenderingOff || !part.gameObject.activeInHierarchy ||
                    (camera.cullingMask & (1<<part.gameObject.layer))==0 ||
                    (storyPackOccluders.Contains(part) && (!packWorn || !part.transform.IsChildOf(storyPackVisual))))continue;
                bool toolPart=storyToolParts.TryGetValue(part,out var tool);
                if(toolPart && !StoryCarriesTool(rig,tool,part))continue;
                var bounds=part.bounds;
                if((bounds.ClosestPoint(camera.transform.position)-camera.transform.position).sqrMagnitude>1.25f*1.25f)
                    continue;
                bool clipOnly=storyClipCandidates.Contains(part);
                bool overlaps=clipOnly && (GeometryUtility.TestPlanesAABB(storyClipMono,bounds) ||
                    (stereo && (GeometryUtility.TestPlanesAABB(storyClipLeft,bounds) ||
                                GeometryUtility.TestPlanesAABB(storyClipRight,bounds))));
                // Preserve the verified wider panel check for the statue, collar,
                // backpack and previously covered worn shield. New pieces target only the video quadrilateral.
                bool legacyPanelCheck=!clipOnly || storyPackOccluders.Contains(part) ||
                    (toolPart && tool.Type==ToolType.Shield && tool.IsHome);
                for(int row=-2;row<=2 && !overlaps && legacyPanelCheck;row++)
                    for(int column=-3;column<=3 && !overlaps;column++)
                    {
                        var point=panel.TransformPoint(new Vector3(column*.226f,row*.223f-.008f,-.020f));
                        var pixel=camera.WorldToViewportPoint(point);
                        if(pixel.z<=camera.nearClipPlane)continue;
                        var ray=camera.ViewportPointToRay(pixel);
                        float toPanel=Vector3.Dot(point-ray.origin,ray.direction);
                        overlaps=toPanel>.02f && (bounds.Contains(ray.origin) ||
                            (bounds.IntersectRay(ray,out float hit) && hit<toPanel-.02f));
                    }
                if(!overlaps)continue;
                storySuppressed.Add(part);
                part.forceRenderingOff=true;
            }
        }

        void RestoreStoryOccluders()
        {
            // Only renderers whose flag was originally false were put in this list.
            foreach(var part in storySuppressed)if(part!=null)part.forceRenderingOff=false;
            storySuppressed.Clear();
        }

        void ReleaseStoryVisibility()
        {
            if(storyVisibilitySubscribed)
            {
                RenderPipelineManager.beginCameraRendering-=BeforeStoryCamera;
                RenderPipelineManager.endCameraRendering-=AfterStoryCamera;
                storyVisibilitySubscribed=false;
            }
            RestoreStoryOccluders();
            storyRenderStack.Clear();
            storyNearOccluders.Clear();
            storyPackOccluders.Clear();
            storyBackpack=null;
            storyPackVisual=null;
            storyClipCandidates.Clear();
            storySeenTools.Clear();
            storyToolParts.Clear();
        }

        void LateUpdate()
        {
            if(storyVideo==null || storyVideoFinished)return;
            var rig=PlayerRig.I;
            var camera=rig!=null?rig.Cam:null;
            bool storyInputFocused=Application.isFocused || Application.isBatchMode;
#if UNITY_EDITOR
            // The isolated lab drives a tracked virtual head even when the editor window is backgrounded.
            // Normal Editor, desktop and headset play still require their real application focus.
            storyInputFocused |= SaveSystem.VrLabProfileActive && XRIn.ForceActive;
#endif
            if(camera==null || !camera.isActiveAndEnabled || (rig.IsXR && !rig.HasValidHeadPose) ||
                !storyInputFocused || DTime.Paused)
            {
                // In XR the camera can retain its last pose after tracking is lost.
                storyGazeTime=0f;
                PauseStoryPlayback();
                return;
            }

            var card=storyVideo.transform;
            var toward=card.position-camera.transform.position;
            var view=camera.WorldToViewportPoint(card.position);
            float margin=storyVideoRunning ? .12f : .22f;
            bool watching=Vector3.Dot(card.forward,toward)>.03f && view.z>camera.nearClipPlane &&
                view.x>margin && view.x<1f-margin && view.y>margin && view.y<1f-margin &&
                Vector3.Dot(camera.transform.forward,toward.normalized)>(storyVideoRunning ? .86f : .94f);
            // Do not turn a single long frame or editor stall into intentional viewing.
            float step=Mathf.Min(Time.unscaledDeltaTime,.05f);
            if(watching)
            {
                storyAwayTime=0f;
                if(storyVideoRunning)return;
                storyGazeTime+=step;
                if(storyGazeTime>=.25f && storyVideo.isPrepared)
                {
                    storyGazeTime=0f;
                    storyVideoRunning=true;
                    if(storyVideoHint!=null)storyVideoHint.gameObject.SetActive(false);
                    storyVideo.Play();
                }
            }
            else
            {
                storyGazeTime=0f;
                if(storyVideoRunning && (storyAwayTime+=Time.unscaledDeltaTime)>=.65f)PauseStoryPlayback();
            }
        }

        void PauseStoryPlayback()
        {
            storyAwayTime=0f;
            if(!storyVideoRunning)return;
            storyVideoRunning=false;
            if(storyVideo!=null)storyVideo.Pause();
            if(storyVideoHint!=null)
            {
                storyVideoHint.text="Посмотри на экран, чтобы продолжить";
                storyVideoHint.gameObject.SetActive(true);
            }
        }

        void StoryVideoEnded(VideoPlayer player)
        {
            if(player!=storyVideo)return;
            storyVideoRunning=false;
            storyVideoFinished=true;
        }

        void StoryVideoFrameReady(VideoPlayer player,long frame)
        {
            if(player!=storyVideo || !storyVideoRunning || storyImage==null || storyTarget==null)return;
            storyImage.SetTexture("_BaseMap",storyTarget);
            player.frameReady-=StoryVideoFrameReady;
            player.sendFrameReadyEvents=false;
        }

        void StoryVideoError(VideoPlayer player,string error)
        {
            if(player!=storyVideo)return;
            if(storyImage!=null)
            {
                var poster=Resources.Load<Texture2D>("DragonEndingPoster");
                storyImage.SetTexture("_BaseMap",poster!=null?poster:Texture2D.blackTexture);
            }
            storyVideoRunning=false;
            storyVideoFinished=true;
            if(storyVideoHint!=null)
            {
                storyVideoHint.text="Ролик недоступен. Можно продолжить.";
                storyVideoHint.gameObject.SetActive(true);
            }
            player.Stop();
            Debug.LogWarning("Dragon epilogue video could not play: "+error);
        }

        void StopStoryVideo()
        {
            ReleaseStoryVisibility();
            if(storyVideo!=null)
            {
                storyVideo.frameReady-=StoryVideoFrameReady;
                storyVideo.errorReceived-=StoryVideoError;
                storyVideo.loopPointReached-=StoryVideoEnded;
                storyVideo.Stop();
                storyVideo.targetTexture=null;
            }
            storyVideo=null;
            storyVideoHint=null;
            storyVideoRunning=storyVideoFinished=false;
            storyGazeTime=storyAwayTime=0f;
            if(storyTarget!=null)
            {
                storyTarget.Release();
                Destroy(storyTarget);
                storyTarget=null;
            }
            if(storyImage!=null)
            {
                Destroy(storyImage);
                storyImage=null;
            }
        }

        static string Duration(float seconds)
        {
            int n=Mathf.FloorToInt(seconds);
            return $"{n/60} мин {n%60:00} с";
        }

        public void ShowResults()
        {
            deathPanel=false;
            var s=Stats ?? new AdventureStats();
            var visited=new List<string>();
            for(int i=0;i<4;i++)if((s.floors&(1<<i))!=0)visited.Add((i+1).ToString());
            string scale=GameFlow.I!=null && GameFlow.I.Save.dragonScaleCollected?"в профиле":"собери на площади";
            Open("Легенда подземелья",
                $"Покоритель подземелья\n"+
                $"Активное время {Duration(s.active)}   Этажи {string.Join(", ",visited)}\n"+
                $"Смерти {s.deaths}   Собрано {s.collected}   Испорчено {s.spoiled}\n"+
                $"Дракон: попыток {s.attempts}   Побед {s.victories}\n"+
                $"Победный бой {Duration(s.winningTime)}   Лучший {Duration(s.best)}\n"+
                $"Всего против дракона {Duration(s.dragonTotal)}\n"+
                $"Доход {s.income}   Расход {s.expenses}   Баланс {Wallet.Coins}\n"+
                $"Блюд {s.dishes}   Заказов {s.orders}\n"+
                $"Обратная чешуя: {scale}\n"+
                "Статистика с начала учёта.");
            Button("Охоты",-.36f,-.272f,ShowHunts);
            Button("Титры",.36f,-.272f,ShowCredits);
            Button("Куда дальше",-.36f,-.405f,ShowRoutes);
            Button("Вернуться к добыче",.36f,-.405f,Close);
        }

        void ShowHunts()
        {
            var s=Stats ?? new AdventureStats();
            string[] names={"Слайм","Ходячий гриб","Мандрагора","Василиск","Живые доспехи","Мимик","Красный дракон"};
            var rows=new List<string>();
            for(int i=0;i<names.Length;i++)rows.Add(names[i]+"   "+(s.hunts!=null && i<s.hunts.Length?s.hunts[i]:0));
            Open("Успешные охоты",string.Join("\n",rows));
            Button("К итогам",0,-.405f,ShowResults);
        }

        void ShowCredits()
        {
            Open("Титры",copy?.credits ?? "Подземелье вкусностей");
            Button("К итогам",-.36f,-.405f,ShowResults);
            Button("Куда дальше",.36f,-.405f,ShowRoutes);
        }

        void ShowRoutes()
        {
            Open("Куда дальше","Покоритель подземелья");
            Button("Таверна",-.36f,.18f,()=>Choose(0));
            Button("Верхние пещеры",.36f,.18f,()=>Choose(1));
            var ruins = Button("Заросшие руины",-.36f,.04f,()=>Choose(2));
            ruins.SetLabel(DungeonManager.FloorDisplayName(2)); Prim.FitWidth(ruins.Label, .58f);
            var fortress = Button("Затерянная крепость",.36f,.04f,()=>Choose(3));
            fortress.SetLabel(DungeonManager.FloorDisplayName(3)); Prim.FitWidth(fortress.Label, .58f);
            var lair = Button("Повторить бой",-.36f,-.10f,()=>Choose(4));
            lair.SetLabel(DungeonManager.FloorDisplayName(4)); Prim.FitWidth(lair.Label, .58f);
            Button("Вернуться к добыче",.36f,-.10f,Close);
            warning=Prim.Text(panel,new Vector3(0,-.265f,-.022f),"",.034f,new Color(1,.71f,.38f));
            Button("К итогам",0,-.435f,ShowResults);
        }

        public void ShowDeath(int lostItems)
        {
            var rig = PlayerRig.I;
            if (rig == null || DungeonManager.I == null) return;
            BestiaryCard.ForceClose();
            BackpackView.ClosePanel();
            Close();
            deathFloor = DungeonManager.I.Level;
            deathPanel = true;
            panel = new GameObject("DeathPanel").transform;
            panel.SetParent(rig.Cam.transform, false);
            panel.localPosition = new Vector3(0, -.025f, .85f);
            HideHud(rig);

            Prim.Cube("Фон", panel, new Vector3(0, 0, .018f), new Vector3(.84f, .39f, .025f),
                new Color(.045f, .085f, .10f), false);
            Prim.Text(panel, new Vector3(0, .126f, -.012f), "Попытка окончена", .045f, new Color(1f, .79f, .39f));
            Prim.Text(panel, new Vector3(0, .064f, -.012f), lostItems > 0 ? $"Потеряна половина добычи: {lostItems} шт." : "Добыча не потеряна", .030f, Color.white);
            string left = rig.IsXR ? "Левый курок" : "Клавиша 1";
            string right = rig.IsXR ? "Правый курок" : "Клавиша 2";
            Prim.Text(panel, new Vector3(-.2f, -.035f, -.012f), left, .030f, new Color(.64f, .92f, .84f));
            Prim.Text(panel, new Vector3(.2f, -.035f, -.012f), right, .030f, new Color(.64f, .92f, .84f));
            Prim.Text(panel, new Vector3(-.2f, -.094f, -.012f), deathFloor == 4 ? "Повторить бой" : "Повторить этаж", .032f, Color.white);
            Prim.Text(panel, new Vector3(.2f, -.094f, -.012f), "В таверну", .032f, Color.white);
            Prim.OnTop(panel);
        }

        public void ChooseDeathAction(bool retry)
        {
            if (DeathOpen) Choose(retry ? deathFloor : 0);
        }
        void Choose(int level)
        {
            var d=DungeonManager.I;
            if(d==null || !d.InDungeon || Fader.I.Busy)return;
            if(level>0 && !DungeonManager.CanEnter(level,true))return;
            if(!deathPanel && confirmed!=level)
            {
                int drops=0;bool trophy=false;
                var rig=PlayerRig.I;
                var world=d.WorldRoot;
                foreach(var loot in DungeonLoot.All)
                {
                    if(loot==null || loot.Amount<=0)continue;
                    // In VR a grabbed drop belongs to the hand, not the dungeon hierarchy.
                    var holder=loot.Holder;
                    bool carried=rig!=null && holder!=null && (holder==rig.Left || holder==rig.Right);
                    if(!carried && (world==null || !loot.transform.IsChildOf(world)))continue;
                    if(loot.Id==ItemId.DragonScale)trophy=true;
                    else drops+=loot.Amount;
                }
                if(drops>0 || trophy)
                {
                    confirmed=level;
                    if(warning!=null)warning.text=(drops>0 ? $"Не убрано в мешочек: {drops} шт. добычи." : "Обратная чешуя ещё не сохранена.")+
                        (trophy?"\nЧешуя будет доступна после следующей победы.":"")+"\nНажми ещё раз, чтобы уйти.";
                    return;
                }
            }
            GameFlow.I?.SaveNow();
            bool wasDeath=deathPanel;
            deathPanel=false;Close();
            if(level==0)d.Exit(wasDeath);
            else
            {
                if(wasDeath)PlayerRig.I.Health.Revive();
                d.Enter(level);
            }
        }
    }
}

