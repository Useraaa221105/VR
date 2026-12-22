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
        HunterNeckGeometry.LiveNeck liveNeck;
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
        public int CollarRepairVertexCount { get; private set; }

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
            if (face != null) { faceSource = face.sharedMesh; faceMotion = BuildFace(faceSource,out var neckData); face.sharedMesh = faceMotion; if(neckData!=null)liveNeck=new HunterNeckGeometry.LiveNeck(face,neckData,a.head,a.chest); CreateEyes(); }
            if (torso != null) { torsoSource = torso.sharedMesh; torsoMotion = BuildCloth(torsoSource,false,torso,a,out var repaired); CollarRepairVertexCount=repaired; torso.sharedMesh = torsoMotion; }
            if (hem != null) { hemSource = hem.sharedMesh; hemMotion = BuildCloth(hemSource,true,hem,a,out _); hem.sharedMesh = hemMotion; }
        }
        static float Smooth(float a, float b, float v) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,v));
        static float Bell(float x,float center,float width) { float q=(x-center)/width; return Mathf.Exp(-q*q); }
        static Mesh BuildFace(Mesh source,out HunterNeckGeometry.NeckData neckData)
        {
            var mesh = HunterNeckGeometry.Clean(source,out neckData); mesh.name = "Hunter subtle living expression and closed neck";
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
        static int CanonicalCollarBone(int i)
        {
            if(i==10||i==11||i==20)return 12; // identical chest bone + bind pose in the audited donor
            if(i==18||i==19)return 17;
            if(i==4)return 3;if(i==8)return 7;return i;
        }
        // Real neck opening correction: prevent the obsolete donor skin from following the HMD
        // behind the newly reconstructed neck, and reshape the collar's inner throat into a continuous
        // curved opening. No faces/materials/UVs are hidden, deleted or recolored; rest of garment is untouched.
        static int RefitInnerCollar(Mesh source,Mesh mesh,Vector3[] vertices)
        {
            var weights=source.boneWeights;var original=(Vector3[])vertices.Clone();
            var changed=new bool[vertices.Length];var shape=new bool[vertices.Length];var group=new float[24];
            int count=0;
            for(int i=0;i<vertices.Length;i++)
            {
                var p=original[i];float x=Mathf.Abs(p.x);
                float radial=(1-Smooth(.085f,.108f,x))*(1-Smooth(.100f,.130f,Mathf.Abs(p.z)));
                if(radial<=0||p.y<=.155f)continue;
                float field=Smooth(.155f,.205f,p.y)*radial;
                var w=weights[i];float total=w.weight0+w.weight1;
                // The game's audited render quality uses the two strongest weights. This local repaired
                // region also stays deterministic when the renderer is configured for more influences.
                if(total>1e-6f)
                {
                    System.Array.Clear(group,0,group.Length);
                    group[CanonicalCollarBone(w.boneIndex0)]+=w.weight0/total;
                    group[CanonicalCollarBone(w.boneIndex1)]+=w.weight1/total;
                    if(field>1e-5f&&group[16]+group[17]>1e-5f)
                    {
                        float neck=group[16]*field,head=group[17]*field;
                        group[16]-=neck;group[17]-=head;group[12]+=neck+head;
                        int k0=0,k1=1;if(group[k1]>group[k0]){k0=1;k1=0;}
                        for(int k=2;k<group.Length;k++){if(group[k]>group[k0]){k1=k0;k0=k;}else if(group[k]>group[k1])k1=k;}
                        float norm=group[k0]+group[k1];
                        if(norm>1e-6f){weights[i]=new BoneWeight{boneIndex0=k0,boneIndex1=k1,weight0=group[k0]/norm,weight1=group[k1]/norm};changed[i]=true;}
                    }
                }
                // V-shaped front with gently higher back and shoulder ends; don't flatten the top edge.
                float ceiling=.155f+.028f*(1-Smooth(-.05f,.10f,p.z))+.018f*Smooth(.018f,.09f,x);
                float fall=Smooth(.155f,.19f,p.y)*radial;
                p.y-=Mathf.Max(0,p.y-ceiling)*fall*.92f;
                if((p-original[i]).sqrMagnitude>1e-14f){vertices[i]=p;changed[i]=true;shape[i]=true;}
                if(changed[i])count++;
            }
            mesh.vertices=vertices;mesh.boneWeights=weights;
            // Keep the entire exterior garment's authored normals. Reconstruct only local normals from
            // the reshaped faces, welding matching positions for shading across texture seams.
            var sourceNormals=source.normals;var tangents=source.tangents;var tris=source.triangles;
            var sums=new System.Collections.Generic.Dictionary<Vector3Int,Vector3>();
            Vector3Int Key(Vector3 p)=>new Vector3Int(Mathf.RoundToInt(p.x*100000f),Mathf.RoundToInt(p.y*100000f),Mathf.RoundToInt(p.z*100000f));
            var selected=new System.Collections.Generic.HashSet<Vector3Int>();
            for(int i=0;i<shape.Length;i++)if(shape[i])selected.Add(Key(original[i]));
            for(int t=0;t<tris.Length;t+=3)
            {
                int a=tris[t],b=tris[t+1],c=tris[t+2];
                Vector3 normal=Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]);
                void Add(int i){var key=Key(original[i]);if(!selected.Contains(key))return;sums.TryGetValue(key,out var old);sums[key]=old+normal;}
                Add(a);Add(b);Add(c);
            }
            for(int i=0;i<vertices.Length;i++)
            {
                if(!shape[i]||!sums.TryGetValue(Key(original[i]),out var n)||n.sqrMagnitude<1e-14f)continue;
                n.Normalize();if(Vector3.Dot(n,sourceNormals[i])<0)n=-n;
                float amount=Smooth(.001f,.014f,Vector3.Distance(original[i],vertices[i]));
                sourceNormals[i]=Vector3.Lerp(sourceNormals[i],n,amount*.82f).normalized;
                Vector3 t=Vector3.ProjectOnPlane((Vector3)tangents[i],sourceNormals[i]).normalized;
                if(t.sqrMagnitude>.5f)tangents[i]=new Vector4(t.x,t.y,t.z,tangents[i].w);
            }
            mesh.normals=sourceNormals;mesh.tangents=tangents;mesh.RecalculateBounds();return count;
        }
        static Mesh BuildCloth(Mesh source,bool skirt,SkinnedMeshRenderer renderer,HunterAvatar avatar,out int repaired)
        {
            repaired=0;
            var mesh=Instantiate(source);mesh.name=skirt?"Hunter authored hem motion":"Hunter authored cape drape";
            var p=source.vertices;var rest=(Vector3[])p.Clone();
            if(!skirt&&source.vertexCount==5622&&source.triangles.Length==22386)
            {
                var bones=renderer!=null?renderer.bones:null;
                if(bones!=null&&bones.Length==24&&bones[12]==avatar.chest&&bones[16]==avatar.neck&&bones[17]==avatar.head
                    &&bones[10]==bones[12]&&bones[11]==bones[12]&&bones[20]==bones[12]&&bones[18]==bones[17]&&bones[19]==bones[17]
                    &&source.bindposes.Length==24&&source.normals.Length==p.Length&&source.tangents.Length==p.Length&&source.boneWeights.Length==p.Length)
                    repaired=RefitInnerCollar(source,mesh,p);
                else
                {
                    // Safe fallback for a rig variant other than the independently audited exact donor.
                    int[] skinOnly={1540,1548,1571,1573,1596,1608,1619,1623,1656,1657,1658,1659,1661,2264,2265,2266,2268,2279,2280,2281,2282,2403,2404,2405,2461,2462,2463,2464,2465,2466,2467,2472,2495,2502,2503,2504,2558,2559,2560,2569,2576,2580,2581,2582,2594,2596,2598,2600,2616,2617,2618,2619,2620,2621,2624,2625,2626,2627,2628,2629,2630,2631,2632,2633,2634,2647,2691,2725,2726,2733,2734,2735,2736,4159,4160,4161,4162,4163,4164,4165,4166,4167,4278,4308,4310,4312,4329,4330,4339,4340,4341,4342,4343,4367,4368,4369,4382,4385,4414,4416,4418,4419,4421,4423};
                    // 103 exclusive skin vertices, audited using seven UV samples per incident polygon and coincident
                    // seam grouping. Move the cropped donor stump down/inward into a continuous shoulder foundation.
                    // Cloth and lining vertices remain byte-identical; no face is erased, so downward view stays solid.
                    foreach(int i in skinOnly){var v=p[i];float t=Smooth(.183f,.248f,v.y);v.x*=1f-.21f*t;v.y-=.031f*t;v.z=Mathf.Lerp(v.z,.006f,.38f*t);p[i]=v;}
                    mesh.vertices=p;mesh.RecalculateBounds();
                }
            }
            var forward=new Vector3[p.Length];var right=new Vector3[p.Length];var left=new Vector3[p.Length];var strap=skirt?new Vector3[p.Length]:null;
            for(int i=0;i<p.Length;i++)
            {
                var v=skirt?p[i]:rest[i];float slack;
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
            if(liveNeck!=null)liveNeck.Update();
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
            liveNeck?.Dispose();
            if(face!=null && face.sharedMesh==faceMotion) face.sharedMesh=faceSource;
            if(torso!=null && torso.sharedMesh==torsoMotion) torso.sharedMesh=torsoSource;
            if(hem!=null && hem.sharedMesh==hemMotion) hem.sharedMesh=hemSource;
            if(eyeRenderer!=null)Destroy(eyeRenderer.gameObject);
            if(eyeMesh!=null)Destroy(eyeMesh);if(eyeMaterial!=null)Destroy(eyeMaterial);
            if(faceMotion!=null)Destroy(faceMotion);if(torsoMotion!=null)Destroy(torsoMotion);if(hemMotion!=null)Destroy(hemMotion);
        }
    }
}
