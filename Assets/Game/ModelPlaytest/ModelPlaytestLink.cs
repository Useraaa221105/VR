using System;
using System.Collections.Generic;
using UnityEngine;
using Podz;

// Render-only bindings. Original gameplay transforms, hit zones and colliders stay authoritative.
[DefaultExecutionOrder(1100)]
public sealed class ModelPlaytestLink : MonoBehaviour
{
    struct Motion
    {
        public Transform source,target;
        public Vector3 startSource,startTarget;
        public Quaternion sourceBasis,targetBasis;
        public bool matchVisibility,rotateRestOffset;
    }
    readonly List<Motion> motions=new List<Motion>();
    Monster owner;
    ModelPlaytestBones rig;
    Transform frame, armorSword, armorHand, armorElbow, armorShoulder, proxyLid;
    Transform armorCore, armorLeftShoulder;
    LivingArmorVisualGait armorGait;
    Transform basiliskNeck,basiliskHead,dragonNeck,dragonHead,dragonJawSource;
    BasiliskGroundedWalk basiliskWalk;
    GameObject dragonScaleMark, dragonWingMark;
    Mesh dragonScaleMarkMesh, dragonWingMarkMesh;
    Vector3 n0,h0,standSkull0;
    Quaternion skullRot0,sourceRot0;
    float armUpper,armLower;
    bool bound;
    BoxCollider priorMimicLid, mimicLeg;
    Vector3 oldLegCenter,oldLegSize;
    bool priorLidEnabled;
    Collider fittedMimicLid;
    Mesh mimicHull;
    struct MimicFoot
    {
        public Transform hip,knee;
        public Quaternion kneeRest;
        public Vector3 toe;
    }
    MimicFoot[] mimicFeet;
    Vector3 mimicGaitLast,mimicGaitDirection;
    float mimicGaitPhase,mimicGaitWeight;
    readonly List<NeckPart> neckParts=new List<NeckPart>();

    sealed class NeckPart
    {
        public Mesh mesh;
        public Transform frame;
        public MonsterPreviewGallery.NeckRestData rest;
        public Vector3[] vertices,normals,weightGradient;
        public float[] weights;
        public Vector3 lastA,lastB;
    }

    public static bool TryInstall(Monster parent)
    {
        var kind=parent.Kind;
        if(kind!=MonsterKind.Armor&&kind!=MonsterKind.Mimic&&kind!=MonsterKind.Dragon&&kind!=MonsterKind.Basilisk)return false;
        if(!parent.HasSavedGeometry)return false;
        var old=parent.GetComponentsInChildren<MeshRenderer>(true);
        ModelPlaytestBones result=null;
        ModelPlaytestLink binding=null;
        var clue=kind==MonsterKind.Armor?Array.Find(old,r=>r!=null&&r.name=="MolluscSlimeInHelm"):null;
        var clueParent=clue!=null?clue.transform.parent:null;
        var cluePosition=clue!=null?clue.transform.localPosition:Vector3.zero;
        var clueRotation=clue!=null?clue.transform.localRotation:Quaternion.identity;
        var clueScale=clue!=null?clue.transform.localScale:Vector3.one;
        try
        {
            result=global::MonsterPreviewGallery.Make(kind,parent.transform);
            if(result==null)throw new InvalidOperationException("visual palette unavailable");
            binding=parent.gameObject.AddComponent<ModelPlaytestLink>();
            binding.owner=parent;binding.rig=result;binding.frame=parent.transform;
            binding.Bind();
            foreach(var renderer in result.GetComponentsInChildren<MeshRenderer>(true))
                if (renderer.gameObject != binding.dragonScaleMark && renderer.gameObject != binding.dragonWingMark)
                    Prim.SetColor(renderer,Color.white,Color.black);
            binding.bound=true;
            binding.LateUpdate();
            if(kind==MonsterKind.Mimic)binding.BindMimicContacts();
            foreach(var r in old) if(r!=null && !binding.Keep(r)) { r.forceRenderingOff=true; r.enabled=false; }
            Debug.Log("[Model Playtest] installed "+kind+" | renderers="+result.GetComponentsInChildren<MeshRenderer>(true).Length+
                      " | colliders="+parent.GetComponentsInChildren<Collider>(true).Length);
            return true;
        }
        catch(Exception e)
        {
            // Validate/attach first and leave originals untouched on failure.
            if(binding!=null)
            {
                binding.ResetMimicContacts();
                Destroy(binding);
            }
            if(clue!=null&&clueParent!=null)
            {
                clue.transform.SetParent(clueParent,false);
                clue.transform.SetLocalPositionAndRotation(cluePosition,clueRotation);
                clue.transform.localScale=clueScale;
            }
            if(result!=null)
            {
                if(result.Head!=null&&!result.Head.IsChildOf(result.transform))Destroy(result.Head.gameObject);
                if(result.Skull!=null&&!result.Skull.IsChildOf(result.transform))Destroy(result.Skull.gameObject);
                Destroy(result.gameObject);
            }
            Debug.LogError("[Model Playtest] fallback "+kind+": "+e.Message);
            return false;
        }
    }

    bool Keep(MeshRenderer r)
    {
        var kind=owner.Kind;
        for(var t=r.transform;t!=null&&t!=frame;t=t.parent)
        {
            var n=t.name;
            if(n.Contains("Cue")||n.Contains("GlowRing")||n.Contains("HuntImpact"))return true;
            if(kind==MonsterKind.Armor&&(n=="Shield"||n=="ShieldReferenceVisual"||n=="MolluscSlimeInHelm"))return true;
            if(kind==MonsterKind.Mimic&&t.GetComponent<Pressable>()!=null)return true;
            if(kind==MonsterKind.Dragon&&(n=="BreathStream"||n=="Жар в пасти"||n.Contains("GoldenThroatScale")||n=="Throat"&&r.transform!=t))return true;
            if(kind==MonsterKind.Basilisk&&(n.Contains("WeakNeckCue")||n=="BasiliskNeckCue"))return true;
        }
        return false;
    }

    Transform Find(Transform parent,string name)
    {
        if(parent==null)return null;
        if(parent.name==name)return parent;
        var fast=parent.Find(name);
        if(fast!=null)return fast;
        foreach(Transform t in parent){var x=Find(t,name);if(x!=null)return x;}
        return null;
    }
    Transform Prefix(Transform parent,string text)
    {
        if(parent==null)return null;
        if(parent.name.StartsWith(text,StringComparison.Ordinal))return parent;
        foreach(Transform t in parent){var x=Prefix(t,text);if(x!=null)return x;}
        return null;
    }
    Transform Required(string path)=>Find(frame,path)??throw new InvalidOperationException("missing original anchor "+path);
    Quaternion LocalBasis(Transform t)=>Quaternion.Inverse(frame.rotation)*t.rotation;
    Vector3 LocalPoint(Transform t)=>frame.InverseTransformPoint(t.position);
    void Follow(Transform target,Transform source,bool visibility=false,bool rotateRestOffset=false)
    {
        if(target==null||source==null)return;
        motions.Add(new Motion {source=source,target=target,sourceBasis=LocalBasis(source),targetBasis=LocalBasis(target),
            startSource=LocalPoint(source),startTarget=LocalPoint(target),matchVisibility=visibility,rotateRestOffset=rotateRestOffset});
    }
    void Bind()
    {
        switch(owner.Kind)
        {
            case MonsterKind.Armor: BindArmor();break;
            case MonsterKind.Mimic: BindMimic();break;
            case MonsterKind.Basilisk: BindBasilisk();break;
            case MonsterKind.Dragon: BindDragon();break;
        }
    }
    Transform L(int i)=>rig.Limbs!=null&&i<rig.Limbs.Length?rig.Limbs[i]:null;
    void BindArmor()
    {
        var helmet=Required("Helmet"); var torso=Required("Torso");
        armorSword=Required("Sword");
        rig.transform.localScale=Vector3.one*.91f;
        armorHand=Find(rig.transform,"K_RightGauntlet");
        armorElbow=Find(rig.transform,"K_RightElbow");
        armorShoulder=L(3);
        if(armorHand==null||armorElbow==null||armorShoulder==null||rig.Head==null||rig.Weapon==null)
            throw new InvalidOperationException("armor visual skeleton incomplete");
        armUpper=Vector3.Distance(armorShoulder.position,armorElbow.position);
        armLower=Vector3.Distance(armorElbow.position,armorHand.position);
        armorCore=Find(rig.transform,"Batched surface");
        armorLeftShoulder=L(2);
        Follow(armorCore,torso,rotateRestOffset:true);
        Follow(L(0),Find(frame,"LegL")); Follow(L(1),Find(frame,"LegR"));
        Follow(L(2),torso,rotateRestOffset:true); Follow(L(3),torso,rotateRestOffset:true);
        if(owner is LivingArmor walkingArmor)
            armorGait=new LivingArmorVisualGait(walkingArmor,frame,L(0),L(1),L(4),L(5));
        // Snapshot code looks under the exact gameplay Helmet. Parent the render-only subtree there too.
        rig.Head.SetParent(helmet,true);
        Vector3 p=helmet.position + frame.TransformVector(new Vector3(0,-.07f,-.015f));
        rig.Head.SetPositionAndRotation(p,helmet.rotation);
        var visorSlime=Find(helmet,"MolluscSlimeInHelm");
        if(visorSlime!=null)
        {
            visorSlime.SetParent(rig.Head,false);
            visorSlime.SetLocalPositionAndRotation(new Vector3(0,.202f,.035f),Quaternion.identity);
            visorSlime.localScale=new Vector3(.76f,.48f,.53f);
        }
    }
    void BindMimic()
    {
        proxyLid=Required("Lid");
        Required("Leg0");Required("ClawL");Required("ClawR");
        if(rig.Jaw==null||rig.Under==null||rig.Limbs==null||rig.Limbs.Length!=8)throw new InvalidOperationException("mimic visual skeleton incomplete");
        rig.transform.localScale=new Vector3(.465f,.82f,.448f);
        rig.transform.localPosition=new Vector3(0,-.017f,0);
        // The visual lid already pivots around the modeled rear hinge. Do not copy the translated legacy collider center.
        int[] old={0,2,4,1,3,5};
        for(int i=0;i<6;i++)Follow(L(i),Find(frame,"Leg"+old[i]),true);
        Follow(L(6),Find(frame,"ClawL"),true);
        Follow(L(7),Find(frame,"ClawR"),true);
        BindMimicGait();
    }

    void BindMimicGait()
    {
        if(rig.Knees==null || rig.Knees.Length<6)return;
        var feet=new MimicFoot[6];
        for(int i=0;i<feet.Length;i++)
        {
            var hip=L(i);
            var knee=rig.Knees[i];
            if(hip==null || knee==null || knee.parent!=hip || hip.parent==null)return;
            // GroundedMimic builds left front/middle/rear, then right front/middle/rear.
            float side=i<3?-1f:1f;
            float splay=i%3==0?.23f:i%3==1?.02f:-.23f;
            feet[i]=new MimicFoot{hip=hip,knee=knee,kneeRest=knee.localRotation,
                toe=new Vector3(side*.203f,-.51f,splay*.66f)*1.03f};
        }
        mimicFeet=feet;
        mimicGaitLast=frame.position;
    }

    void PoseMimicGait()
    {
        if(mimicFeet==null)return;
        Vector3 travel=frame.position-mimicGaitLast;
        mimicGaitLast=frame.position;
        travel.y=0f;
        bool upright=!owner.Dead &&
            (owner.State=="Раскрыт" || owner.State=="Бегство" || owner.State=="Замах");
        // Preserve the saved vulnerable leg and grip alignment throughout flip/pull.
        // Follow already reapplied the authored hip pose earlier in this LateUpdate.
        foreach(var foot in mimicFeet)if(foot.knee!=null)foot.knee.localRotation=foot.kneeRest;
        if(!upright){mimicGaitWeight=0f;mimicGaitPhase=0f;return;}

        float dt=DTime.Delta;
        const float cycleDistance=.48f;
        float step=travel.magnitude;
        if(step>.45f){step=0f;mimicGaitWeight=0f;}
        if(dt>0f && step>.0005f)
        {
            mimicGaitDirection=travel/step;
            mimicGaitPhase=Mathf.Repeat(mimicGaitPhase+step/cycleDistance,1f);
        }
        if(dt>0f)
            mimicGaitWeight=Mathf.MoveTowards(mimicGaitWeight,
                Mathf.Clamp01(step/Mathf.Max(.001f,dt)/.45f),dt*10f);

        float floor=owner.RoomBounds.min.y;
        for(int i=0;i<mimicFeet.Length;i++)
        {
            var foot=mimicFeet[i];
            if(foot.hip==null||foot.knee==null)continue;
            // Alternating tripods: left front + left rear + right middle, then opposite.
            float phase=Mathf.Repeat(mimicGaitPhase+(i%2==0?0f:.5f),1f);
            float swing=Mathf.Clamp01(phase*2f-1f);
            float offset=(phase<.5f ? Mathf.Lerp(.25f,-.25f,phase*2f) :
                Mathf.SmoothStep(-.25f,.25f,swing))*cycleDistance*mimicGaitWeight;
            float arc=Mathf.Sin(Mathf.PI*swing);
            var toe=foot.knee.TransformPoint(foot.toe);
            var target=toe+mimicGaitDirection*offset;
            // The revealed prefab stands floor + .30m. Keep that authored root
            // and only bring its nearby toe contact down to paving on that level.
            if(Mathf.Abs(frame.position.y-floor-.30f)<.055f && Mathf.Abs(toe.y-floor)<.145f)
                target.y=Mathf.MoveTowards(toe.y,floor+.022f,.10f);
            target.y+=.072f*arc*arc*mimicGaitWeight;
            if((target-toe).sqrMagnitude>1e-7f)AimMimicFoot(foot,target);
        }
    }

    static void AimMimicFoot(MimicFoot leg,Vector3 worldTarget)
    {
        // Solve in the common art parent's space so the model's nonuniform world
        // scale does not split a shell joint. Only the two visual bones rotate.
        var hip=leg.hip;
        var knee=leg.knee;
        var p=hip.parent;
        if(p==null)return;
        Vector3 h=hip.localPosition;
        Vector3 k=p.InverseTransformPoint(knee.position);
        Vector3 t=p.InverseTransformPoint(knee.TransformPoint(leg.toe));
        Vector3 delta=p.InverseTransformPoint(worldTarget)-h;
        float upper=Vector3.Distance(h,k), lower=Vector3.Distance(k,t), raw=delta.magnitude;
        if(upper<.01f || lower<.01f || raw<.001f)return;
        var axis=delta/raw;
        float len=Mathf.Clamp(raw,Mathf.Abs(upper-lower)+.002f,upper+lower-.002f);
        float along=(upper*upper-lower*lower+len*len)/(2f*len);
        var bend=Vector3.ProjectOnPlane(k-h,axis);
        if(bend.sqrMagnitude<1e-6f)return;
        float lateral=Mathf.Sqrt(Mathf.Max(0f,upper*upper-along*along));
        var kneeAt=h+axis*along+bend.normalized*lateral;
        var toeAt=h+axis*len;
        hip.localRotation=Quaternion.FromToRotation(k-h,kneeAt-h)*hip.localRotation;
        var actualKnee=p.InverseTransformPoint(knee.position);
        var after=p.InverseTransformPoint(knee.TransformPoint(leg.toe))-actualKnee;
        var inverse=Quaternion.Inverse(hip.localRotation);
        knee.localRotation=Quaternion.FromToRotation(inverse*after,inverse*(toeAt-actualKnee))*knee.localRotation;
    }

    void BindMimicContacts()
    {
        priorMimicLid=proxyLid.GetComponent<BoxCollider>();
        mimicLeg=Required("Leg0").GetComponent<BoxCollider>();
        if(priorMimicLid==null||mimicLeg==null)throw new InvalidOperationException("mimic original hit zone missing");
        priorLidEnabled=priorMimicLid.enabled;
        oldLegCenter=mimicLeg.center;
        oldLegSize=mimicLeg.size;
        // A low-resolution closed hull, anchored to the same rear hinge as the rendered oak.
        // One hit zone preserves the original one-contact-per-swing cooldown.
        const int steps=12, n=steps+3;
        var vertices=new Vector3[n*2];
        for(int side=0;side<2;side++)
        {
            float x=side==0?-.762f:.762f;
            for(int i=0;i<=steps;i++)
            {
                float t=Mathf.PI*i/steps;
                var normal=new Vector3(0,.515f*Mathf.Sin(t),-.295f*Mathf.Cos(t)).normalized;
                vertices[side*n+i]=new Vector3(x,.295f*Mathf.Sin(t),.515f*(1-Mathf.Cos(t)))+.037f*normal;
            }
            vertices[side*n+steps+1]=new Vector3(x,-.062f,1.067f);
            vertices[side*n+steps+2]=new Vector3(x,-.062f,-.037f);
        }
        var indices=new List<int>();
        for(int i=1;i<n-1;i++)
        {
            indices.Add(0);indices.Add(i+1);indices.Add(i);
            indices.Add(n);indices.Add(n+i);indices.Add(n+i+1);
        }
        for(int i=0;i<n;i++)
        {
            int j=(i+1)%n;
            indices.Add(i);indices.Add(j);indices.Add(n+j);
            indices.Add(i);indices.Add(n+j);indices.Add(n+i);
        }
        mimicHull=new Mesh {name="Mimic arched lid physics"};
        mimicHull.SetVertices(vertices);mimicHull.SetTriangles(indices,0);mimicHull.RecalculateBounds();
        var go=new GameObject("Mimic Roof Hit Zone");
        go.transform.SetParent(rig.Jaw,false);
        go.layer=proxyLid.gameObject.layer;
        var c=go.AddComponent<MeshCollider>();
        fittedMimicLid=c;
        c.convex=true;c.sharedMesh=mimicHull;c.isTrigger=priorMimicLid.isTrigger;
        HitZone.Add(go,owner,Zone.Lid);
        priorMimicLid.enabled=false;
        // The vulnerable collider follows the shape of the pale leg, but the original grasp anchor
        // and the rule enabling it only after the flip remain exactly where they were.
        mimicLeg.center=new Vector3(-2.304f,.550f,.883f);
        mimicLeg.size=new Vector3(1.94f,1.595f,1.60f);
    }

    void ResetMimicContacts()
    {
        if(priorMimicLid!=null)priorMimicLid.enabled=priorLidEnabled;
        if(mimicLeg!=null && oldLegSize.sqrMagnitude>0){mimicLeg.center=oldLegCenter;mimicLeg.size=oldLegSize;}
        if(fittedMimicLid!=null){fittedMimicLid.enabled=false;Destroy(fittedMimicLid.gameObject);}
    }
    void BindBasilisk()
    {
        basiliskHead=Required("Head");basiliskNeck=Required("Neck");
        var tail=Required("TailSnake");
        if(rig.Head==null||rig.Skull==null||rig.Tail==null||rig.Jaw==null)throw new InvalidOperationException("basilisk visual skeleton incomplete");
        rig.transform.localScale=Vector3.one*.88f;
        standSkull0=LocalPoint(rig.Skull);skullRot0=LocalBasis(rig.Skull);
        n0=LocalPoint(basiliskNeck); h0=LocalPoint(basiliskHead);sourceRot0=LocalBasis(basiliskHead);
        Follow(rig.Tail,Find(frame,"LivingSnakeTailVisual")??tail);
        basiliskWalk=new BasiliskGroundedWalk(rig.transform,L(0),L(1));
        SetupNeck(rig.Head, false);
    }
    void BindDragon()
    {
        dragonHead=Required("HeadPivot");
        var motion = owner.GetComponent<DragonReferenceMotion>();
        dragonJawSource = motion != null ? motion.Jaw : null;
        Required("HeadPivot/BreathStream");Required("HeadPivot/Throat");
        var paw=Required("Paw");var tail=Required("Tail");
        if(rig.Head==null||rig.Skull==null||rig.Tail==null||rig.Jaw==null)throw new InvalidOperationException("dragon visual skeleton incomplete");
        rig.transform.localScale=Vector3.one*1.65f; // Same proportions as the approved stand.
        standSkull0=LocalPoint(rig.Skull);skullRot0=LocalBasis(rig.Skull);
        // Runtime starts asleep but its full reference pose is deliberately raised.
        h0=new Vector3(0,3.4f,3.4f);n0=standSkull0;
        sourceRot0=Quaternion.identity;
        rig.Skull.SetParent(dragonHead,true);
        rig.Skull.localPosition=new Vector3(0,.341f,-.007f);
        rig.Skull.localRotation=Quaternion.identity;
        rig.Skull.localScale=Vector3.one*1.65f;
        rig.Skull.name="Local detail: skull and jaw";
        // Only the stand's decorative duplicate scale is excluded by the template;
        // the approved ribbed throat stays visible. The real weak point has its own collider.
        var tailMotion=Find(frame,"TailDragonVisual")??tail;
        Follow(rig.Tail,tailMotion);
        var left=Find(frame,"WingLDragonVisual")??Find(frame,"WingL");
        var right=Find(frame,"WingRDragonVisual")??Find(frame,"WingR");
        Follow(L(4),left);Follow(L(5),right);
        if(L(4)!=null)L(4).name="WingL · local visual";
        if(L(5)!=null)L(5).name="WingR · local visual";
        // The right front render must follow the same animated child used for
        // the saved Paw hit-center offset, while inheriting its attack parent.
        Follow(L(1),Find(paw,"SculptedJointedDragonLeg")??paw);
        foreach(var t in frame.GetComponentsInChildren<Transform>(true))
        {
            if(t.parent!=frame||t.name!="SculptedJointedDragonLeg")continue;
            Vector3 p=t.localPosition;
            if(p.z>0&&p.x<0)Follow(L(0),t);
            if(p.z<0)Follow(L(p.x<0?2:3),t);
        }
        SetupNeck(rig.Head,true);
        dragonNeck=rig.Head;
        dragonScaleMark = DragonScar(rig.transform.Find("Batched surface"), Find(frame,"Разлом чешуи"),
            "Разлом чешуи · отметка фазы", false, out dragonScaleMarkMesh);
        dragonWingMark = DragonScar(L(4) != null ? L(4).Find("Batched surface") : null, Find(frame,"Надрыв перепонки"),
            "Wing · надрыв перепонки после падения", true, out dragonWingMarkMesh);
    }

    // Keep the approved surface mesh and colliders. Fit the existing crack/tear colours
    // to the current batched shell, because the legacy marks sit outside this narrower wing.
    static GameObject DragonScar(Transform surface, Transform oldMark, string name, bool wing, out Mesh mesh)
    {
        mesh = null;
        var filter = surface != null ? surface.GetComponent<MeshFilter>() : null;
        var template = oldMark != null ? oldMark.GetComponent<MeshRenderer>() : null;
        if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable ||
            template == null || template.sharedMaterial == null) return null;
        var shell = filter.sharedMesh.vertices;
        var shellTriangles = filter.sharedMesh.triangles;
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uv = new List<Vector2>();
        var indices = new List<int>();

        bool Project(Vector3 rayStart, Vector3 ray, out Vector3 point, out Vector3 normal)
        {
            point = normal = Vector3.zero;
            float best = float.PositiveInfinity;
            for (int i = 0; i + 2 < shellTriangles.Length; i += 3)
            {
                var a = shell[shellTriangles[i]];
                var uAxis = shell[shellTriangles[i + 1]] - a;
                var vAxis = shell[shellTriangles[i + 2]] - a;
                var h = Vector3.Cross(ray, vAxis);
                float determinant = Vector3.Dot(uAxis, h);
                if (Mathf.Abs(determinant) < .000001f) continue;
                float inverse = 1f / determinant;
                var delta = rayStart - a;
                float u = Vector3.Dot(delta, h) * inverse;
                if (u < 0f || u > 1f) continue;
                var q = Vector3.Cross(delta, uAxis);
                float v = Vector3.Dot(ray, q) * inverse;
                if (v < 0f || u + v > 1f) continue;
                float distance = Vector3.Dot(vAxis, q) * inverse;
                if (distance <= 0f || distance >= best) continue;
                best = distance;
                normal = Vector3.Cross(uAxis, vAxis).normalized;
                if (Vector3.Dot(normal, ray) > 0) normal = -normal;
            }
            if (float.IsPositiveInfinity(best)) return false;
            point = rayStart + ray * best + normal * .009f;
            return true;
        }

        void Trace(int side, params Vector2[] trace)
        {
            bool hadPoint = false;
            Vector3 last = Vector3.zero, lastNormal = Vector3.zero;
            float lastWidth = 0f;
            int samples = (trace.Length - 1) * 2;
            for (int i = 0; i <= samples; i++)
            {
                int segment = Mathf.Min(i / 2, trace.Length - 2);
                var p = Vector2.Lerp(trace[segment], trace[segment + 1], (i - 2 * segment) * .5f);
                var origin = wing ? new Vector3(p.x, p.y, side > 0 ? 1.4f : -3.5f)
                    : new Vector3(side * 1.35f, p.y, p.x);
                var direction = (wing ? Vector3.back : Vector3.left) * side;
                if (!Project(origin, direction, out var at, out var n)) { hadPoint = false; continue; }
                float width = (wing ? .025f : .020f) * (.36f + .64f * Mathf.Sin(Mathf.PI * i / samples));
                var tangent = at - last;
                if (hadPoint && tangent.sqrMagnitude > .00001f && tangent.sqrMagnitude < .24f * .24f)
                {
                    var across = Vector3.Cross((lastNormal + n).normalized, tangent).normalized;
                    if (across.sqrMagnitude > .5f)
                    {
                        int k = vertices.Count;
                        vertices.Add(last - across * lastWidth); vertices.Add(at - across * width);
                        vertices.Add(at + across * width); vertices.Add(last + across * lastWidth);
                        normals.Add(lastNormal); normals.Add(n); normals.Add(n); normals.Add(lastNormal);
                        uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.one); uv.Add(Vector2.up);
                        indices.Add(k); indices.Add(k + 1); indices.Add(k + 2);
                        indices.Add(k); indices.Add(k + 2); indices.Add(k + 3);
                    }
                }
                last = at; lastNormal = n; lastWidth = width; hadPoint = true;
            }
        }

        for (int side = -1; side <= 1; side += 2)
        {
            if (wing)
            {
                Trace(side, new Vector2(-.69f,.89f), new Vector2(-.67f,.76f), new Vector2(-.61f,.63f),
                    new Vector2(-.64f,.52f), new Vector2(-.54f,.40f));
                Trace(side, new Vector2(-.61f,.63f), new Vector2(-.56f,.61f), new Vector2(-.52f,.52f));
            }
            else
            {
                Trace(side, new Vector2(.78f,1.30f), new Vector2(.67f,1.24f), new Vector2(.64f,1.16f),
                    new Vector2(.54f,1.12f), new Vector2(.48f,1.02f), new Vector2(.34f,.98f));
                Trace(side, new Vector2(.64f,1.16f), new Vector2(.58f,1.23f), new Vector2(.49f,1.27f));
            }
        }
        if (indices.Count == 0) return null;
        mesh = new Mesh { name = name };
        mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uv); mesh.SetTriangles(indices, 0, true);
        var mark = new GameObject(name);
        mark.SetActive(false);
        mark.transform.SetParent(surface, false);
        mark.layer = surface.gameObject.layer;
        mark.AddComponent<MeshFilter>().sharedMesh = mesh;
        var render = mark.AddComponent<MeshRenderer>();
        render.sharedMaterial = template.sharedMaterial;
        var material = render.sharedMaterial;
        Prim.SetColor(render, material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color, Color.black);
        render.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        render.receiveShadows = template.receiveShadows;
        return mark;
    }

    void SetupNeck(Transform parent,bool dragon)
    {
        foreach(var filter in parent.GetComponentsInChildren<MeshFilter>(true))
        {
            var t=filter.transform;
            // Do not bend the skull or jaw; those are animated as coherent hard parts.
            if(t.IsChildOf(rig.Skull))continue;
            if(t.parent!=parent && (!dragon || rig.Throat==null || !t.IsChildOf(rig.Throat)))continue;
            if(filter==null||filter.sharedMesh==null)continue;
            var source=filter.sharedMesh;
            var rest=global::MonsterPreviewGallery.GetNeckRest(source);
            var instance=Instantiate(source);
            instance.MarkDynamic();filter.sharedMesh=instance;
            var count=rest.VertexCount;
            var w=new float[count];
            var gradient=new Vector3[count];
            float low=dragon?.98f:.93f, high=dragon?2.45f:1.86f;
            Vector3 axis=dragon?Vector3.forward:Vector3.up;
            Matrix4x4 toMonster=frame.worldToLocalMatrix*t.localToWorldMatrix;
            Vector3 slope=toMonster.transpose.MultiplyVector(axis)/(high-low);
            for(int i=0;i<count;i++)
            {
                float a=Mathf.InverseLerp(low,high,Vector3.Dot(toMonster.MultiplyPoint3x4(rest.Position(i)),axis));
                w[i]=Mathf.SmoothStep(0,1,a);
                gradient[i]=slope*(6*a*(1-a));
            }
            neckParts.Add(new NeckPart{mesh=instance,frame=t,rest=rest,vertices=new Vector3[count],weights=w,
                normals=new Vector3[count],weightGradient=gradient,lastA=Vector3.one*999,lastB=Vector3.one*999});
        }
    }
    void Warp(Vector3 a,Vector3 b)
    {
        foreach(var part in neckParts)
        {
            if(part.mesh==null||part.frame==null)continue;
            if((part.lastA-a).sqrMagnitude+(part.lastB-b).sqrMagnitude<.0000008f)continue;
            part.lastA=a;part.lastB=b;
            Vector3 va=part.frame.InverseTransformVector(frame.TransformVector(a));
            Vector3 vb=part.frame.InverseTransformVector(frame.TransformVector(b));
            for(int i=0;i<part.vertices.Length;i++)
            {
                float w=part.weights[i];
                part.vertices[i]=part.rest.Position(i)+va*(4*w*(1-w))+vb*w;
                // Transport authored normals with the local deformation. No per-frame
                // normal rebuild, and no lighting tearing on the feather/scute seams.
                if(part.rest.NormalCount!=part.vertices.Length)continue;
                Vector3 derivative=va*(4-8*w)+vb;
                Vector3 slope=part.weightGradient[i];
                float jacobian=1+Vector3.Dot(slope,derivative);
                Vector3 n=part.rest.Normal(i);
                part.normals[i]=jacobian>.20f?(n-slope*(Vector3.Dot(derivative,n)/jacobian)).normalized:n;
            }
            part.mesh.SetVertices(part.vertices);
            if(part.rest.NormalCount==part.vertices.Length)part.mesh.SetNormals(part.normals);
            part.mesh.RecalculateBounds();
        }
    }

    void LateUpdate()
    {
        if(!bound||owner==null||rig==null)return;
        if(owner.Asleep&&!owner.Dead)
        {
            // Do not freeze a basilisk talon in midair while the creature sleeps out of range.
            basiliskWalk?.SettleBeforeSleeping(DTime.Delta);
            return;
        }
        foreach(var m in motions)
        {
            if(m.source==null||m.target==null)continue;
            if(m.matchVisibility && m.target.gameObject.activeSelf!=m.source.gameObject.activeInHierarchy)
                m.target.gameObject.SetActive(m.source.gameObject.activeInHierarchy);
            Quaternion delta=LocalBasis(m.source)*Quaternion.Inverse(m.sourceBasis);
            Vector3 offset=m.startTarget-m.startSource;
            // Armor torso and pauldrons orbit the real collider pivot, not the floor origin.
            Vector3 p=LocalPoint(m.source)+(m.rotateRestOffset?delta*offset:offset);
            m.target.SetPositionAndRotation(frame.TransformPoint(p),frame.rotation*delta*m.targetBasis);
        }
        if(owner.Kind==MonsterKind.Armor)
        {
            var upperShift=armorGait!=null?armorGait.Update(DTime.Delta):Vector3.zero;
            if(upperShift.sqrMagnitude>0f)
            {
                if(armorCore!=null)armorCore.position+=upperShift;
                if(armorLeftShoulder!=null)armorLeftShoulder.position+=upperShift;
                armorShoulder.position+=upperShift;
            }
            AlignSword();
        }
        else if(owner.Kind==MonsterKind.Mimic)
        {
            PoseMimicGait();
            bool open=owner.State!="Маскировка";
            if(rig.Under.gameObject.activeSelf!=open)rig.Under.gameObject.SetActive(open);
            if(rig.Jaw!=null)
            {
                float breathing = proxyLid == null ? 0f : Mathf.Asin(Mathf.Clamp01((proxyLid.localPosition.y-.50f)/.8446f))*Mathf.Rad2Deg;
                rig.Jaw.localRotation=Quaternion.Euler(open?(owner.State=="Замах"?-21:-10):-breathing,0,0);
            }
        }
        else if(owner.Kind==MonsterKind.Basilisk && basiliskHead!=null)
        {
            basiliskWalk?.Update(!owner.Dead && (owner.State=="\u041f\u0430\u0442\u0440\u0443\u043b\u044c" ||
                owner.State=="\u041d\u0430\u0441\u0442\u0443\u043f\u0430\u0435\u0442"),DTime.Delta);
            Vector3 b=LocalPoint(basiliskHead)-h0;
            Vector3 a=Vector3.ClampMagnitude(LocalPoint(basiliskNeck)-n0-b*.42f,.26f);
            bool down=owner.State=="Клюв застрял"||owner.State=="Клевок";
            Warp(a,b);
            var rot=LocalBasis(basiliskHead)*Quaternion.Inverse(sourceRot0)*skullRot0;
            if(down)rot=Quaternion.Euler(28,0,0)*rot;
            rig.Skull.SetPositionAndRotation(frame.TransformPoint(standSkull0+b),frame.rotation*rot);
            rig.Jaw.localRotation=Quaternion.Euler(owner.State=="Клевок"?12:0,0,0);
        }
        else if(owner is Dragon dragon&&dragonNeck!=null&&dragonHead!=null)
        {
            Vector3 end=LocalPoint(rig.Skull)-standSkull0;
            Warp(Vector3.zero,end);
            // Retain the approved fire/mouth cue alignment; for bite, wake and last breath
            // read the authored jaw after its LateUpdate instead of forcing the mouth shut.
            rig.Jaw.localRotation = dragon.State=="Огонь" ? Quaternion.Euler(27,0,0) :
                dragon.State=="Вдох" ? Quaternion.Euler(14,0,0) :
                dragonJawSource != null ? dragonJawSource.localRotation : Quaternion.identity;
            if (dragonScaleMark != null && dragonScaleMark.activeSelf != dragon.ScalesDamaged)
                dragonScaleMark.SetActive(dragon.ScalesDamaged);
            if (dragonWingMark != null && dragonWingMark.activeSelf != dragon.WingDamaged)
                dragonWingMark.SetActive(dragon.WingDamaged);
        }
    }
    void AlignSword()
    {
        if(armorSword==null||armorHand==null)return;
        Vector3 target=armorSword.position-frame.TransformVector(frame.InverseTransformDirection(armorSword.forward)*.42f);
        Vector3 a=armorShoulder.position, diff=target-a;
        float len=Mathf.Max(.001f,diff.magnitude);
        Vector3 axis=diff/len;
        if(len>armUpper+armLower-.001f)
        {
            a+=axis*(len-armUpper-armLower+.002f);
            armorShoulder.position=a;
            len=armUpper+armLower-.002f;
        }
        len=Mathf.Max(Mathf.Abs(armUpper-armLower)+.003f,len);
        float along=(armUpper*armUpper-armLower*armLower+len*len)/(2*len);
        float offset=Mathf.Sqrt(Mathf.Max(0,armUpper*armUpper-along*along));
        var bend=Vector3.ProjectOnPlane(armorElbow.position-a,axis);
        if(bend.sqrMagnitude<.0001f)bend=Vector3.ProjectOnPlane(-frame.up+frame.right*.32f,axis);
        Vector3 b=a+axis*along+bend.normalized*offset;
        armorShoulder.rotation=Quaternion.FromToRotation(armorElbow.position-a,b-a)*armorShoulder.rotation;
        armorElbow.position=b;
        armorElbow.rotation=Quaternion.FromToRotation(armorHand.position-b,target-b)*armorElbow.rotation;
        armorHand.position=target;
        rig.Weapon.SetPositionAndRotation(target,armorSword.rotation*Quaternion.Euler(90,0,0));
    }
    void OnDestroy()
    {
        foreach(var x in neckParts)if(x.mesh!=null)Destroy(x.mesh);
        if(mimicHull!=null)Destroy(mimicHull);
        if(dragonScaleMarkMesh!=null)Destroy(dragonScaleMarkMesh);
        if(dragonWingMarkMesh!=null)Destroy(dragonWingMarkMesh);
    }
}