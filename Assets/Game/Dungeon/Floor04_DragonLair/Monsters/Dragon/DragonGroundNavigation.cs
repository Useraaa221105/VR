using System;
using UnityEngine;

namespace Podz
{
    // Floor-four only. The coarse path is a suggestion; each translation and turn still tests the boss pose.
    sealed class DragonGroundNavigation
    {
        const float Cell = 2.25f, RouteRadius = 1.65f, WallMargin = 2.7f;
        const int Mask = Physics.DefaultRaycastLayers;
        static readonly (int x, int z)[] Neighbors =
        {
            (1,0), (0,1), (-1,0), (0,-1), (1,1), (-1,1), (-1,-1), (1,-1)
        };
        // Lightweight checks for the walking silhouette. The torso itself uses its saved BoxCollider.
        static readonly Vector3[] OuterPoints =
        {
            new Vector3(-4.65f,3.35f,-1.55f), new Vector3(4.65f,3.35f,-1.55f),
            new Vector3(-3.2f,3.15f,-2.0f), new Vector3(3.2f,3.15f,-2.0f),
            new Vector3(.35f,1.05f,-4.55f), new Vector3(.62f,.9f,-6.10f),
            new Vector3(0,3.15f,3.1f), new Vector3(0,3.35f,4.35f)
        };
        readonly Transform owner, player;
        readonly BoxCollider torso;
        readonly Vector3 torsoPosition, torsoCenter, torsoHalf;
        readonly Quaternion torsoRotation;
        readonly Bounds bounds;
        readonly Collider[] overlaps = new Collider[32];
        readonly RaycastHit[] hits = new RaycastHit[32];
        readonly sbyte[] walkable;
        readonly bool[] closed;
        readonly int[] parent, waypoints;
        readonly float[] cost;
        readonly int nx, nz;
        readonly Vector3 gridStart;
        int remaining;
        float refresh;
        Vector3 lastGoal;
        public string Mode { get; private set; } = "idle";
        public Vector3 Target { get; private set; }

        public DragonGroundNavigation(Transform owner, Transform player, BoxCollider torso, Bounds room)
        {
            this.owner = owner;
            this.player = player;
            this.torso = torso;
            bounds = room;
            torsoPosition = owner.InverseTransformPoint(torso.transform.position);
            torsoCenter = owner.InverseTransformPoint(torso.transform.TransformPoint(torso.center));
            torsoHalf = Vector3.Scale(torso.size * .5f, torso.transform.lossyScale) * .985f;
            torsoRotation = Quaternion.Inverse(owner.rotation) * torso.transform.rotation;
            // Do not cache the floor penetration of the crouched wake-up pose as a permanent obstacle.
            var clearance = Vector3.up * Mathf.Max(0, torsoHalf.y + .12f - torsoCenter.y);
            torsoPosition += clearance;
            torsoCenter += clearance;
            gridStart = new Vector3(room.min.x + WallMargin, owner.position.y, room.min.z + WallMargin);
            nx = Mathf.FloorToInt((room.size.x - 2*WallMargin) / Cell) + 1;
            nz = Mathf.FloorToInt((room.size.z - 2*WallMargin) / Cell) + 1;
            int n = nx*nz;
            walkable = new sbyte[n];
            closed = new bool[n];
            parent = new int[n];
            waypoints = new int[n];
            cost = new float[n];
        }

        bool World(Collider c) => c != null && !c.transform.IsChildOf(owner) &&
            (player == null || !c.transform.IsChildOf(player));

        public float PoseOverlap(Vector3 pos, Quaternion rot)
        {
            var limit = bounds.extents - new Vector3(WallMargin,0,WallMargin);
            var delta = pos-bounds.center;
            float obstruction = 6*Mathf.Max(0, Mathf.Max(Mathf.Abs(delta.x)-limit.x, Mathf.Abs(delta.z)-limit.z));
            var facing = rot*torsoRotation;
            int count = Physics.OverlapBoxNonAlloc(pos+rot*torsoCenter, torsoHalf, overlaps, facing, Mask, QueryTriggerInteraction.Ignore);
            if(count == overlaps.Length) return obstruction+100;
            for(int i=0;i<count;i++)
            {
                var other=overlaps[i];
                if(World(other) && Physics.ComputePenetration(torso,pos+rot*torsoPosition,facing,
                    other,other.transform.position,other.transform.rotation,out _,out float depth))
                    obstruction += 5*depth;
            }
            foreach(var point in OuterPoints)
            {
                var sample=pos+rot*point;
                count=Physics.OverlapSphereNonAlloc(sample,.28f,overlaps,Mask,QueryTriggerInteraction.Ignore);
                if(count==overlaps.Length)return obstruction+100;
                for(int i=0;i<count;i++)if(World(overlaps[i]))
                {
                    float depth=.28f-Vector3.Distance(sample,overlaps[i].ClosestPoint(sample));
                    obstruction+=Mathf.Max(0,depth)*.45f;
                }
            }
            return obstruction;
        }

        public bool CameraClear(Vector3 next, Quaternion facing, Vector3 eye)
        {
            var local = Quaternion.Inverse(facing*torsoRotation) * (eye-(next+facing*torsoCenter));
            var clearance = torsoHalf+Vector3.one*.32f;
            return Mathf.Abs(local.x)>clearance.x || Mathf.Abs(local.y)>clearance.y || Mathf.Abs(local.z)>clearance.z;
        }

        bool SegmentClear(Vector3 from,Vector3 to)
        {
            var d=to-from;
            if(d.sqrMagnitude<.01f)return true;
            int count=Physics.SphereCastNonAlloc(from+Vector3.up*1.82f,RouteRadius,d.normalized,hits,d.magnitude,
                Mask,QueryTriggerInteraction.Ignore);
            if(count==hits.Length)return false;
            for(int i=0;i<count;i++)if(World(hits[i].collider))return false;
            return true;
        }

        Vector3 Point(int node) => gridStart+new Vector3((node%nx)*Cell,0,(node/nx)*Cell);
        bool ClearCell(int node)
        {
            if(walkable[node]!=0)return walkable[node]>0;
            int n=Physics.OverlapSphereNonAlloc(Point(node)+Vector3.up*1.82f,RouteRadius,overlaps,Mask,QueryTriggerInteraction.Ignore);
            bool clear=n<overlaps.Length;
            for(int i=0;i<n&&clear;i++)clear=!World(overlaps[i]);
            walkable[node]=(sbyte)(clear?1:-1);
            return clear;
        }
        int NearestStart(Vector3 from)
        {
            float best=7*7;
            int start=-1;
            for(int i=0;i<cost.Length;i++)
            {
                var point=Point(i);
                float d=(from-point).sqrMagnitude;
                if(d>=best || !ClearCell(i) || !SegmentClear(from,point))continue;
                best=d;start=i;
            }
            return start;
        }
        void Plan(Vector3 from, Vector3 goal)
        {
            remaining=0; lastGoal=goal; refresh=.82f;
            Array.Clear(walkable,0,walkable.Length);
            Array.Clear(closed,0,closed.Length);
            Array.Fill(cost,float.PositiveInfinity);
            int start=NearestStart(from);
            if(start<0)return;
            cost[start]=0;parent[start]=-1;
            int best=start;
            float bestRemaining=Vector3.Distance(Point(start),goal);
            for(int search=0;search<cost.Length;search++)
            {
                int next=-1;
                float low=float.PositiveInfinity;
                for(int i=0;i<cost.Length;i++)if(!closed[i]&&!float.IsPositiveInfinity(cost[i]))
                {
                    float estimate=cost[i]+Vector3.Distance(Point(i),goal);
                    if(estimate<low){low=estimate;next=i;}
                }
                if(next<0)break;
                closed[next]=true;
                var point=Point(next);
                float distance=Vector3.Distance(point,goal);
                if(distance<bestRemaining){best=next;bestRemaining=distance;}
                if(distance<Cell*.8f)break;
                foreach(var (dx,dz) in Neighbors)
                {
                    int x=next%nx+dx,z=next/nx+dz;
                    if(x<0||x>=nx||z<0||z>=nz)continue;
                    int i=z*nx+x;
                    float g=cost[next]+(dx!=0&&dz!=0?Cell*1.414214f:Cell);
                    if(closed[i]||g>=cost[i]||!ClearCell(i)||!SegmentClear(point,Point(i)))continue;
                    cost[i]=g;parent[i]=next;
                }
            }
            // Only keep the portion that improves on walking to the initial cell.
            if(best==start && bestRemaining>Cell*.8f)return;
            for(int i=best;i>=0;i=parent[i])waypoints[remaining++]=i;
        }
        void SetTarget(Vector3 value, string mode)
        {
            Target=value;
            Mode=mode;
        }
        public Vector3 Steer(Vector3 from,Vector3 goal,float dt,bool obstructed)
        {
            refresh-=dt;
            if(!obstructed && SegmentClear(from,goal))
            {
                remaining=0;
                SetTarget(goal,"direct");
                return goal-from;
            }
            if(refresh<=0 && (remaining==0||obstructed||(lastGoal-goal).sqrMagnitude>4f))Plan(from,goal);
            while(remaining>0 && (Point(waypoints[remaining-1])-from).sqrMagnitude<.80f*.80f)remaining--;
            if(remaining==0){SetTarget(goal,"clearance");return goal-from;}
            SetTarget(Point(waypoints[remaining-1]),"waypoint");
            return Target-from;
        }

        public void MarkEscape(Vector3 target) => SetTarget(target,"backstep");
        public void Reset() { remaining=0;refresh=0;Mode="idle";Target=owner.position; }
    }
}

