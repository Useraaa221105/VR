using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace Podz.EditorLab
{
    [InitializeOnLoad]
    public static class SpicePlayCheck
    {
        const string Key = "Podz.SpiceCheck";
        static SpicePlayCheck()
        {
            if (!Application.isBatchMode) return;
            EditorApplication.playModeStateChanged += mode =>
            {
                if (!SessionState.GetBool(Key,false)) return;
                if (mode == PlayModeStateChange.EnteredPlayMode)
                {
                    Debug.Log("[SpiceQA] Scene started");
                    if (!GameFlow.I || !SaveSystem.VrLabProfileActive) { EditorApplication.Exit(3); return; }
                    GameFlow.I.StartCoroutine(Guarded());
                }
                if (mode == PlayModeStateChange.EnteredEditMode)
                {
                    SessionState.EraseBool(Key);
                    EditorApplication.Exit(SessionState.GetInt(Key+"Exit",4));
                }
            };
        }

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run in batch mode only");
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Main.unity");
            SaveSystem.ArmEditorVrLabProfile(Guid.NewGuid().ToString("N"),false);
            SessionState.SetBool(Key,true);
            SessionState.SetInt(Key+"Exit",4);
            EditorApplication.isPlaying = true;
        }

        static IEnumerator Guarded()
        {
            using var checks = Checks();
            while (true)
            {
                try
                {
                    if (!checks.MoveNext())
                    {
                        Debug.Log("[SpiceQA] COMPLETE");
                        SessionState.SetInt(Key+"Exit",0);
                        break;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                    SessionState.SetInt(Key+"Exit",2);
                    break;
                }
                yield return checks.Current;
            }
            EditorApplication.isPlaying = false;
        }

        static void Require(bool value,string message)
        {
            if(!value) throw new Exception("[SpiceQA] FAIL "+message);
            Debug.Log("[SpiceQA] PASS "+message);
        }
        static object Call(object o,string method,params object[] args) =>
            o.GetType().GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).Invoke(o,args);

        static void Photo(string name,Vector3 eye,Vector3 focus,float fov)
        {
            var camera=new GameObject("SpiceCheckCamera").AddComponent<Camera>();
            camera.enabled=false;
            camera.transform.position=eye;
            camera.transform.LookAt(focus);
            camera.fieldOfView=fov;
            camera.nearClipPlane=name=="SpicePots" ? 1.33f : .02f;
            var rt=RenderTexture.GetTemporary(960,648,24);
            var old=RenderTexture.active;
            camera.targetTexture=rt;
            var hidden = new System.Collections.Generic.List<Renderer>();
            foreach (var renderer in PlayerRig.I.GetComponentsInChildren<Renderer>())
            {
                if (renderer.forceRenderingOff || renderer.GetComponentInParent<SpiceShaker>() ||
                    (name=="SpicePour" && renderer.GetComponentInParent<HunterAvatar>())) continue;
                renderer.forceRenderingOff = true;
                hidden.Add(renderer);
            }
            try { camera.Render(); }
            finally { foreach (var renderer in hidden) renderer.forceRenderingOff = false; }
            RenderTexture.active=rt;
            var texture=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            texture.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
            texture.Apply();
            System.IO.File.WriteAllBytes("Logs/"+name+".png",texture.EncodeToPNG());
            RenderTexture.active=old;
            camera.targetTexture=null;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.Destroy(texture);
            UnityEngine.Object.Destroy(camera.gameObject);
        }

        static System.Collections.Generic.IEnumerator<object> Checks()
        {
            for(int i=0;i<10;i++) yield return null;
            Require(Cauldron.All.Count==2 && RecipeScreen.All.Count==2,"both pots and screens");
            var pot=Cauldron.All[0];
            var other=Cauldron.All[1];
            var screen=RecipeScreen.All.Find(s=>s.Cauldron==pot);
            var rig=PlayerRig.I;
            var hand=rig.Right;
            var cam=rig.Cam.transform;
            Require(!rig.IsXR && !DTime.Paused,"desktop, running");
            foreach(Spice kind in Enum.GetValues(typeof(Spice)))
            {
                var jar=SpiceShaker.Find(kind);
                var renderers=jar.GetComponentsInChildren<MeshRenderer>();
                Require(renderers.Length==3 && Array.Exists(renderers,r=>r.sharedMaterial.shader.name=="Podz/Tavern/SpiceGlass"),
                    kind+" model and glass");
                foreach(var mr in renderers)
                    Require(mr.bounds.size.y<.24f && mr.bounds.size.y>.025f,kind+" "+mr.name+" "+mr.bounds.size.ToString("F3"));
            }
            rig.Teleport(pot.MouthPosition + new Vector3(1.45f,-1.2f,0),-90);
            yield return null;
            Require((bool)Call(pot,"TryAddWater",false),"water");
            yield return null;
            yield return null;
            Photo("SpicePots",pot.MouthPosition+new Vector3(1.92f,.43f,-.32f),pot.MouthPosition+Vector3.up*.50f,65);
            var center=SpiceShaker.Find(Spice.Pepper).transform.position;
            Photo("SpiceRack",center+new Vector3(.14f,.63f,-1),center+new Vector3(.14f,.10f,0),37);
            var r=Recipes.All[0];
            foreach(var item in r.Items) Call(pot,"AddProduct",item,true);
            yield return null;
            yield return null;
            Require(pot.State==SoupState.Cooking && screen.MissingCount==1 && pot.IconsMissing==1,"both views need salt");
            Require(screen.GetComponentsInChildren<TextMesh>().Length==0,"no text");
            typeof(Cauldron).GetField("_progress",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(pot,r.CookTime-.001f);
            yield return null;
            yield return null;
            Require(pot.WaitingForSpices && pot.Portions==0 && !pot.StirNow,"timer waits without portions");
            Require(!(bool)Call(pot,"CanScoop"),"cannot scoop early");
            var salt=SpiceShaker.Find(Spice.Salt);
            var previousPosition=cam.position;
            var previousRotation=cam.rotation;
            cam.position=salt.transform.position+new Vector3(0,.57f,-.86f);
            cam.LookAt(salt.transform.position+Vector3.up*.09f);
            Physics.SyncTransforms();
            hand.PcInteract();
            cam.SetPositionAndRotation(previousPosition,previousRotation);
            Require(ReferenceEquals(hand.Held,salt),"held salt");
            cam.LookAt(pot.MouthPosition);
            Physics.SyncTransforms();
            hand.PcInteract();
            yield return new WaitForSeconds(.47f);
            Photo("SpicePour",pot.MouthPosition+new Vector3(.89f,.51f,.49f),pot.MouthPosition+Vector3.up*.13f,45);
            var grains=GameObject.Find("Grains_Salt").GetComponent<ParticleSystem>();
            Require(grains.particleCount>0 && grains.GetComponent<ParticleSystemRenderer>().mesh,"salt particles");
            yield return new WaitForSeconds(.85f);
            Require(pot.State==SoupState.Ready && pot.Portions==pot.BatchPortions && pot.Stars==3,"desktop pour completes soup");
            Require(pot.IconsMissing==0 && screen.MissingCount==0,"icons gone");
            Require(other.State==SoupState.Empty,"second pot unchanged");
            Call(hand,"DesktopThrow",rig.Left);
            Require(salt.Holder==null && salt.transform.position.y>.85f,"return");
            Call(pot,"BeginDrain");
            Call(pot,"EndDrain");
            Require(pot.State==SoupState.Empty,"reset");
            Require((bool)Call(pot,"TryAddWater",false),"water after reset");
            for(int i=0;i<3;i++) Call(pot,"AddSpice",Spice.Salt);
            foreach(var item in r.Items) Call(pot,"AddProduct",item,true);
            typeof(Cauldron).GetField("_progress",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(pot,r.CookTime-.001f);
            yield return null;
            yield return null;
            Require(pot.State==SoupState.Ready && pot.Oversalted,"oversalt first stage");
            Call(pot,"BeginDrain");
            Call(pot,"EndDrain");
            Require(GameFlow.I.SelectTavernStage(2),"second stage");
            Require((bool)Call(pot,"TryAddWater",false),"water for herbs");
            r=Recipes.All[2];
            foreach(var item in r.Items) Call(pot,"AddProduct",item,true);
            typeof(Cauldron).GetField("_progress",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(pot,r.CookTime-.001f);
            yield return null;
            yield return null;
            Require(pot.WaitingForSpices && screen.MissingCount==2,"two herbs");
            var herbs=SpiceShaker.Find(Spice.Herbs);
            var home=herbs.transform.position;
            using(var input=new VirtualVrInput())
            {
                var frame=VrInputFrame.Neutral();
                for(int i=0;i<5;i++) {input.Queue(frame); yield return null;}
                Require(rig.IsXR,"virtual headset");
                frame.right.pose=VirtualVrInput.FromWorldPose(home+Vector3.up*.085f,Quaternion.identity);
                frame.right.grip=1;
                for(int i=0;i<4;i++) {input.Queue(frame); yield return null;}
                Require(ReferenceEquals(hand.Held,herbs),"right Grip");
                var above=pot.MouthPosition+Vector3.up*.32f;
                var miss=above+Vector3.right*.78f;
                frame.right.pose=VirtualVrInput.FromWorldPose(miss,Quaternion.Euler(0,0,160));
                for(int i=0;i<4;i++) {input.Queue(frame); yield return null;}
                Require(screen.MissingCount==2,"miss outside the rim");
                frame.right.pose=VirtualVrInput.FromWorldPose(above,Quaternion.identity);
                for(int i=0;i<3;i++) {input.Queue(frame); yield return null;}
                var down=Quaternion.Euler(0,0,170);
                frame.right.pose=VirtualVrInput.FromWorldPose(above,down);
                for(int i=0;i<12;i++) {input.Queue(frame); yield return null;}
                Require(pot.WaitingForSpices && screen.MissingCount==1,"one portion per tilt");
                frame.right.pose=VirtualVrInput.FromWorldPose(above,Quaternion.identity);
                for(int i=0;i<3;i++) {input.Queue(frame); yield return null;}
                frame.right.pose=VirtualVrInput.FromWorldPose(above,down);
                for(int i=0;i<4;i++) {input.Queue(frame); yield return null;}
                Require(pot.State==SoupState.Ready && !pot.Oversalted && screen.MissingCount==0,"second tilt completes soup");
                var place=home+new Vector3(.31f,.12f,0);
                frame.right.pose=VirtualVrInput.FromWorldPose(place,Quaternion.identity);
                for(int i=0;i<3;i++) {input.Queue(frame); yield return null;}
                frame.right.grip=0;
                input.Queue(frame);
                yield return new WaitForSeconds(.55f);
                Require(!herbs.Holder && Vector3.Distance(herbs.transform.position,place-Vector3.up*.12f)<.08f,"placed on counter");
                frame.left.pose=frame.right.pose;
                frame.left.grip=1;
                input.Queue(frame);
                yield return null;
                yield return null;
                Require(herbs.Holder==rig.Left,"left Grip");
                frame.left.pose=VirtualVrInput.FromWorldPose(home+Vector3.back*1.2f,Quaternion.identity);
                input.Queue(frame);
                yield return null;
                yield return null;
                frame.left.grip=0;
                input.Queue(frame);
                yield return new WaitForSeconds(.85f);
                Require(Vector3.Distance(herbs.transform.position,home)<.025f,"floor returns to rack");
            }
            yield return null;
            yield return null;
            Call(pot,"BeginDrain");
            Call(pot,"EndDrain");
            Require(GameFlow.I.SelectTavernStage(3),"third stage");
            GameFlow.I.Save.dragonDefeated=true;
            var timer=typeof(Cauldron).GetField("_progress",BindingFlags.Instance|BindingFlags.NonPublic);
            foreach (var recipe in Recipes.All)
            {
                Require((bool)Call(other,"TryAddWater",false),"small pot water");
                foreach(var item in recipe.Items) Call(other,"AddProduct",item,true);
                foreach(var pair in recipe.Spices)
                    for(int n=0;n<pair.Value;n++) Call(other,"AddSpice",pair.Key);
                Require(other.State==SoupState.Cooking && other.Recipe==recipe,"wait until timer "+recipe.Index);
                timer.SetValue(other,recipe.CookTime-.001f);
                yield return null;
                yield return null;
                Require(other.State==SoupState.Ready && !other.Oversalted,"small pot ready "+recipe.Index);
                Call(other,"BeginDrain");
                Call(other,"EndDrain");
            }
            Call(other,"TryAddWater",false);
            foreach(var item in r.Items) Call(other,"AddProduct",item,true);
            timer.SetValue(other,r.CookTime-.001f);
            yield return null;
            yield return null;
            Require(other.WaitingForSpices,"small pot waits");
            Call(other,"BeginDrain");
            Require(!(bool)Call(other,"AddSpice",Spice.Herbs),"reject during drain");
            Call(other,"EndDrain");
            Require(!other.WaitingForSpices && other.State==SoupState.Empty,"drain while waiting");
            Call(pot,"TryAddWater",false);
            foreach(var item in Recipes.All[0].Items) Call(pot,"AddProduct",item,true);
            var bowl=Bowl.Clean;
            hand.Grab(bowl);
            Require(!(bool)Call(pot,"TryScoop",bowl),"cannot fill early");
            Call(pot,"AddSpice",Spice.Salt);
            timer.SetValue(pot,pot.Recipe.CookTime-.001f);
            yield return null;
            yield return null;
            Require((bool)Call(pot,"TryScoop",bowl) && bowl.Recipe==Recipes.All[0] && !bowl.HalfPrice,"serve seasoned soup");
        }
    }
}
