using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    // Presentation only. Never moves the tracked head, camera, tool mounts or colliders.
    [DefaultExecutionOrder(110)]
    public sealed class HunterAppearanceMotion : MonoBehaviour
    {
        const string ResourceRoot = "Hunter/MedievalHunter02/Wardrobe/LiveAppearance/";
        HunterAvatar avatar;
        SkinnedMeshRenderer face, torso, hem;
        Mesh faceSource, torsoSource, hemSource, faceMotion, torsoMotion, hemMotion, eyeMesh;
        Material eyeMaterial;
        MeshRenderer eyeRenderer;
        Vector3[] sourceGrid, vertices, normals;
        Vector2[] uv;
        int columns, rows, patchSize;
        float phase, lastYaw, clothAngle, clothLag, previousClosure = -1f;
        Vector3 lastChest;
        Vector2 gaze, goalGaze, lastGaze = new Vector2(999,999);
        int gazeIndex;
        float nextGaze = .9f;
        bool havePose;
        public float BlinkAmount { get; private set; }
        public Vector2 GazeAmount => gaze;
        public float CapeAmount => clothLag;
        public int EyeVertexCount => eyeMesh != null ? eyeMesh.vertexCount : 0;

        public void Bind(HunterAvatar a)
        {
            if (avatar == a) return;
            avatar = a;
            foreach (var r in a.head.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.enabled && r.sharedMesh != null && r.sharedMaterial != null && r.sharedMaterial.name == "HunterNaturalHead") { face = r; break; }
            foreach (Transform child in a.chest)
                if (child.name.EndsWith("[02PBR]", StringComparison.Ordinal) && child.TryGetComponent<SkinnedMeshRenderer>(out var s) && s.enabled) { torso = s; break; }
            foreach (Transform child in a.waist)
                if (child.name.EndsWith("[02PBR]", StringComparison.Ordinal) && child.TryGetComponent<SkinnedMeshRenderer>(out var s) && s.enabled) { hem = s; break; }
            if (face != null) { faceSource = face.sharedMesh; faceMotion = BuildFace(faceSource); face.sharedMesh = faceMotion; CreateEyes(); }
            if (torso != null) { torsoSource = torso.sharedMesh; torsoMotion = BuildCloth(torsoSource,false); torso.sharedMesh = torsoMotion; }
            if (hem != null) { hemSource = hem.sharedMesh; hemMotion = BuildCloth(hemSource,true); hem.sharedMesh = hemMotion; }
        }
        static float Smooth(float a, float b, float v) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,v));
        static float Bell(float x,float center,float width) { float q=(x-center)/width; return Mathf.Exp(-q*q); }
        static Mesh BuildFace(Mesh source)
        {
            var mesh = HunterNeckGeometry.Clean(source); mesh.name = "Hunter subtle living expression and closed neck";
            var p=mesh.vertices; var delta=new Vector3[p.Length];
            // Sculpted on fitted head coordinates: corners of lips, cheeks and brow. Eye apertures are invariant.
            for(int i=0;i<p.Length;i++)
            {
                var v=p[i]; float f=Smooth(.070f,.092f,v.z), ax=Mathf.Abs(v.x);
                float lips=Bell(ax,.022f,.009f)*Bell(v.y,-.025f,.010f)*f;
                float cheek=Bell(ax,.035f,.014f)*Bell(v.y,-.006f,.014f)*f;
                float brow=Bell(ax,.035f,.024f)*Bell(v.y,.060f,.007f)*f;
                // Do not deform the carefully fitted lid rim or hairline.
                float aperture=1f-Smooth(.008f,.018f,Mathf.Abs(v.y-.037f));
                brow*=1f-aperture; cheek*=1f-aperture;
                delta[i]=new Vector3(Mathf.Sign(v.x)*lips*.0007f,lips*.0020f+cheek*.0009f+brow*.0014f,cheek*.0007f);
            }
            mesh.AddBlendShapeFrame("QuietExpression",100f,delta,null,null);
            return mesh;
        }
        static Mesh BuildCloth(Mesh source,bool skirt)
        {
            var mesh=Instantiate(source);mesh.name=skirt?"Hunter authored hem motion":"Hunter authored cape drape";
            var p=source.vertices;
            if(!skirt&&source.vertexCount==5622&&source.triangles.Length==22386)
            {
                // Proven visible donor skin only: every incident triangle is sampled skin, every coincident UV-seam
                // variant is included, and no collar/lining vertex is moved. Retract overlap without opening any hole.
                int[] skinOnly={1540,1573,1596,1608,1656,1661,2403,2464,2465,2467,2495,2558,2559,2560,2569,2576,2581,2582,2596,2600,2616,2620,2621,2625,2626,2627,2628,2629,2630,2631,2632,2633,2733,2735,2736,4159,4163,4164,4165,4166,4167,4308,4340,4341,4342,4343,4367,4369,4418,4419,4421,4423};
                foreach(int i in skinOnly){var v=p[i];float t=Smooth(.19f,.245f,v.y);v.x*=1f-.10f*t;v.y-=.010f*t;v.z=Mathf.Lerp(v.z,.006f,.13f*t);p[i]=v;}
                mesh.vertices=p;mesh.RecalculateBounds();
            }
            var forward=new Vector3[p.Length];var right=new Vector3[p.Length];var left=new Vector3[p.Length];var strap=skirt?new Vector3[p.Length]:null;
            for(int i=0;i<p.Length;i++)
            {
                var v=p[i];float slack;
                if(skirt)
                {
                    // Waist and trouser legs stay planted; only outer short tunic hem can flex.
                    slack=Smooth(-.055f,-.235f,v.y)*(1-Smooth(-.32f,-.41f,v.y));
                    slack*=Smooth(.105f,.205f,Mathf.Abs(v.x))*Smooth(.055f,.13f,Mathf.Abs(v.z));
                }
                else
                {
                    // Hood collar/buckles and shoulders are anchors. Back hanging cloth never moves into the body.
                    slack=Smooth(-.095f,-.185f,v.z)*Smooth(.17f,-.03f,v.y)*(1-Smooth(-.14f,-.25f,v.y));
                }
                float side=Mathf.Sign(v.x), outZ=skirt?Mathf.Sign(v.z):-1f;
                forward[i]=new Vector3(side*.002f,0f,outZ*.012f)*slack;
                // Sway is also outward: this prevents the drape from being driven into the torso during turns.
                right[i]=new Vector3(.009f,.004f*side,outZ*.004f)*slack;
                left[i]=new Vector3(-.009f,-.004f*side,outZ*.004f)*slack;
                if(skirt)
                {
                    // A tiny independent outward flex of the hanging side leather, not the buckle or any mount.
                    float leather=Smooth(.145f,.205f,Mathf.Abs(v.x))*Smooth(.085f,.145f,v.z)
                        *Smooth(.04f,-.035f,v.y)*(1-Smooth(-.11f,-.17f,v.y));
                    strap[i]=new Vector3(side*.0015f,.0008f,.0025f)*leather;
                }
            }
            mesh.AddBlendShapeFrame("DrapeLift",100f,forward,null,null);
            mesh.AddBlendShapeFrame("DrapeRight",100f,right,null,null);
            mesh.AddBlendShapeFrame("DrapeLeft",100f,left,null,null);
            if(skirt)mesh.AddBlendShapeFrame("BeltSideFlex",100f,strap,null,null);
            return mesh;
        }
        void CreateEyes()
        {
            var data=Resources.Load<TextAsset>(ResourceRoot+"HunterLiveEyes");
            var atlas=Resources.Load<Texture2D>(ResourceRoot+"HunterLiveEyesAtlas");
            if(data==null||atlas==null) return;
            using(var br=new BinaryReader(new MemoryStream(data.bytes)))
            {
                if(br.ReadUInt32()!=0x59453248u) return;
                columns=br.ReadInt32();rows=br.ReadInt32();
                if(columns<2||rows<2||columns>65||rows>33) return;
                patchSize=columns*rows;sourceGrid=new Vector3[2*patchSize];
                for(int i=0;i<sourceGrid.Length;i++) sourceGrid[i]=new Vector3(br.ReadSingle(),br.ReadSingle(),br.ReadSingle());
            }
            var obj=new GameObject("Hunter fitted eyeballs and moving eyelids");
            obj.layer=face.gameObject.layer;obj.transform.SetParent(face.transform,false);
            eyeMaterial=new Material(face.sharedMaterial){name="Hunter fitted eye & skin material"};
            eyeMaterial.SetTexture("_BaseMap",atlas);eyeMaterial.SetTexture("_BumpMap",null);eyeMaterial.DisableKeyword("_NORMALMAP");
            eyeMaterial.SetFloat("_Smoothness",.27f);eyeMaterial.SetFloat("_Metallic",0f);
            eyeMaterial.SetFloat("_Surface",1);eyeMaterial.SetFloat("_Blend",0);
            eyeMaterial.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);eyeMaterial.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            eyeMaterial.SetFloat("_SrcBlendAlpha",(float)BlendMode.One);eyeMaterial.SetFloat("_DstBlendAlpha",(float)BlendMode.OneMinusSrcAlpha);
            eyeMaterial.SetFloat("_ZWrite",0);eyeMaterial.SetOverrideTag("RenderType","Transparent");
            eyeMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");eyeMaterial.DisableKeyword("_ALPHAPREMULTIPLY_ON");eyeMaterial.renderQueue=(int)RenderQueue.Transparent;
            eyeMesh=new Mesh{name="Hunter two eyeball surfaces and four animated lids"};eyeMesh.MarkDynamic();
            vertices=new Vector3[6*patchSize];uv=new Vector2[vertices.Length];normals=new Vector3[vertices.Length];
            var triangles=new int[6*(columns-1)*(rows-1)*6];int t=0;
            for(int patch=0;patch<6;patch++) for(int y=0;y<rows-1;y++) for(int x=0;x<columns-1;x++)
            {
                int i=patch*patchSize+y*columns+x;
                // X and Y decrease in imported projection, so this winding faces forwards.
                triangles[t++]=i;triangles[t++]=i+1;triangles[t++]=i+columns+1;
                triangles[t++]=i;triangles[t++]=i+columns+1;triangles[t++]=i+columns;
            }
            UpdateEyes(0,Vector2.zero,true,false);eyeMesh.triangles=triangles;
            eyeMesh.bounds=new Bounds(new Vector3(0,.040f,.095f),new Vector3(.14f,.065f,.035f));
            obj.AddComponent<MeshFilter>().sharedMesh=eyeMesh;
            eyeRenderer=obj.AddComponent<MeshRenderer>();eyeRenderer.sharedMaterial=eyeMaterial;
            eyeRenderer.shadowCastingMode=ShadowCastingMode.Off;eyeRenderer.receiveShadows=true;
        }
        Vector3 Sample(int eye,float x,float y)
        {
            x=Mathf.Clamp(x,0,columns-1);y=Mathf.Clamp(y,0,rows-1);
            int a=Mathf.Min((int)x,columns-2),b=Mathf.Min((int)y,rows-2);float u=x-a,v=y-b;
            int i=eye*patchSize+b*columns+a;
            return Vector3.Lerp(Vector3.Lerp(sourceGrid[i],sourceGrid[i+1],u),Vector3.Lerp(sourceGrid[i+columns],sourceGrid[i+columns+1],u),v);
        }
        void UpdateEyes(float closure,Vector2 direction,bool shape,bool commit=true)
        {
            if(eyeMesh==null)return;
            for(int patch=0;patch<6;patch++)
            {
                int kind=patch/2, eye=patch%2;int start=patch*patchSize;
                for(int j=0;j<rows;j++) for(int i=0;i<columns;i++)
                {
                    int k=start+j*columns+i;
                    float s=(float)i/(columns-1),t=(float)j/(rows-1), span=Mathf.Sin(Mathf.PI*s);
                    float h=kind==0?t:kind==1?t*closure*.78f:1-t*closure*.22f;
                    if(shape)
                    {
                        var v=Sample(eye,i,h*(rows-1));
                        // Curved fitted surface, eyelid thickness follows closure not an independent floating rectangle.
                        v.z+=kind==0?.00045f:.00082f+.00016f*span*Mathf.Sin(Mathf.PI*t)*closure;
                        vertices[k]=v;
                        var dx=Sample(eye,i+.5f,h*(rows-1))-Sample(eye,i-.5f,h*(rows-1));
                        var dy=Sample(eye,i,h*(rows-1)+.5f)-Sample(eye,i,h*(rows-1)-.5f);
                        var n=Vector3.Cross(dx,dy).normalized;normals[k]=n.sqrMagnitude>.5f?n:Vector3.forward;
                    }
                    if(kind==0)
                    {
                        // Preserve the approved painted iris texture; bounded gaze moves the eye surface texture,
                        // weighted toward its central pupil so the lash/white boundary cannot drift.
                        float influence=span*span*Mathf.Pow(Mathf.Sin(Mathf.PI*t),2);
                        s=Mathf.Clamp01(s+direction.x*influence*.095f);t=Mathf.Clamp01(t+direction.y*influence*.07f);
                    }
                    uv[k]=new Vector2((eye*256+3+250*s)/512f,1f-(kind*256+3+250*t)/768f);
                }
            }
            if(shape){eyeMesh.vertices=vertices;eyeMesh.normals=normals;}
            eyeMesh.uv=uv;
            if(commit){previousClosure=closure;lastGaze=direction;}
        }
        static float Blink(float elapsed)
        {
            if(elapsed<0||elapsed>.195f)return 0;
            if(elapsed<.075f)return Mathf.SmoothStep(0,1,elapsed/.075f);
            if(elapsed<.087f)return 1;
            return Mathf.SmoothStep(1,0,(elapsed-.087f)/.108f);
        }
        void LateUpdate()
        {
            if(avatar==null || avatar.chest==null || !avatar.chest.gameObject.activeInHierarchy) {havePose=false;return;}
            float dt=Mathf.Clamp(Time.deltaTime,.0001f,.05f);phase+=dt;
            float yaw=avatar.chest.eulerAngles.y;var pos=avatar.chest.position;
            var velocity=havePose?(pos-lastChest)/dt:Vector3.zero;
            float dy=havePose?Mathf.DeltaAngle(lastYaw,yaw)/dt:0;
            if(velocity.sqrMagnitude>16){velocity=Vector3.zero;dy=0;}
            lastChest=pos;lastYaw=yaw;havePose=true;
            float horizontal=Vector3.ProjectOnPlane(velocity,Vector3.up).magnitude;
            float target=Mathf.Clamp01(horizontal/2.3f)*.80f + .055f + .04f*Mathf.Sin(phase*1.6f);
            clothLag=Mathf.Lerp(clothLag,Mathf.Clamp01(target),1-Mathf.Exp(-dt*5f));
            clothAngle=Mathf.Lerp(clothAngle,Mathf.Clamp(-dy/180f,-1,1),1-Mathf.Exp(-dt*5f));
            if(torsoMotion!=null)ApplyCloth(torso,torsoSource,clothLag,clothAngle);
            if(hemMotion!=null)ApplyCloth(hem,hemSource,clothLag*.62f,clothAngle*.62f);
            // Reproducible, irregular blink spacing and small voluntary saccades; no global random or gameplay state.
            float cycle=Mathf.Repeat(phase,12.9f);
            BlinkAmount=Mathf.Max(Blink(cycle-2.25f),Mathf.Max(Blink(cycle-6.55f),Blink(cycle-10.95f)));
            if(phase>=nextGaze)
            {
                gazeIndex=(gazeIndex+1)%7;
                switch(gazeIndex){case 1:goalGaze=new Vector2(.48f,-.14f);break;case 2:goalGaze=Vector2.zero;break;case 3:goalGaze=new Vector2(-.55f,.08f);break;case 4:goalGaze=new Vector2(.12f,.4f);break;case 5:goalGaze=new Vector2(-.22f,-.30f);break;default:goalGaze=Vector2.zero;break;}
                nextGaze=phase+1.55f+.19f*gazeIndex;
            }
            gaze=Vector2.Lerp(gaze,goalGaze,1-Mathf.Exp(-dt*15f));
            if(faceMotion!=null)face.SetBlendShapeWeight(faceSource.blendShapeCount,18f+12f*Mathf.Sin(phase*.68f)+8f*BlinkAmount);
            if(eyeMesh!=null && eyeRenderer!=null && eyeRenderer.isVisible && (Mathf.Abs(previousClosure-BlinkAmount)>.001f || (lastGaze-gaze).sqrMagnitude>.00002f))
                UpdateEyes(BlinkAmount,gaze,Mathf.Abs(previousClosure-BlinkAmount)>.001f);
        }
        static void ApplyCloth(SkinnedMeshRenderer r,Mesh source,float lift,float turn)
        {
            int i=source.blendShapeCount;r.SetBlendShapeWeight(i,lift*100);r.SetBlendShapeWeight(i+1,Mathf.Max(0,turn)*100);r.SetBlendShapeWeight(i+2,Mathf.Max(0,-turn)*100);
            int belt=r.sharedMesh.GetBlendShapeIndex("BeltSideFlex");if(belt>=0)r.SetBlendShapeWeight(belt,Mathf.Clamp01(lift*.66f+Mathf.Abs(turn)*.23f)*100f);
        }
        void OnDestroy()
        {
            if(face!=null && face.sharedMesh==faceMotion) face.sharedMesh=faceSource;
            if(torso!=null && torso.sharedMesh==torsoMotion) torso.sharedMesh=torsoSource;
            if(hem!=null && hem.sharedMesh==hemMotion) hem.sharedMesh=hemSource;
            if(eyeRenderer!=null)Destroy(eyeRenderer.gameObject);
            if(eyeMesh!=null)Destroy(eyeMesh);if(eyeMaterial!=null)Destroy(eyeMaterial);
            if(faceMotion!=null)Destroy(faceMotion);if(torsoMotion!=null)Destroy(torsoMotion);if(hemMotion!=null)Destroy(hemMotion);
        }
    }
}
