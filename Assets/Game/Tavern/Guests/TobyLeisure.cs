using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    public partial class Toby
    {
        enum Leisure { Rest, Roam, Look, FindChair, Sit, Read, Stand, FindFire, Warm, CoolHands }

        sealed class Chair
        {
            public readonly Collider Fixture;
            public readonly int Table;
            public Chair(Collider fixture, int table) { Fixture = fixture; Table = table; }
            public Transform At => Fixture.transform;
        }

        const float WalkPace = 1.24f, ChairStep = .92f, QuickChairStep = 1.52f;
        const float ChairSide = .65f;
        static readonly Vector3 FireFeet = new Vector3(7.55f, 0, -5.13f);
        static readonly Vector3[] Patrol =
        {
            new Vector3(7.74f, 0, -.16f),
            new Vector3(8.34f, 0, 4.58f),
            new Vector3(6.82f, 0, -3.33f),
            new Vector3(9.63f, 0, .14f),
            new Vector3(8.31f, 0, 5.47f)
        };

        readonly List<Chair> _chairs = new List<Chair>(7);
        TobyHallWalk _walk;
        TobyLeisureLook _leisureLook;
        TobyPose _pose;
        float _poseBlend, _leisureTime;
        Leisure _leisure;
        Chair _chair, _previousChair;
        Vector3 _approach, _patrolGoal;
        int _lap;
        bool _goToFire, _triedOtherExit;

        void InstallHallWalk()
        {
            _walk = new TobyHallWalk(transform);
            if (Kitchen.I == null) return;
            var kitchen = Kitchen.I.transform;
            // Primary seats are the actual authored VisitorChairs used by the guests.
            foreach (Transform child in kitchen)
            {
                if (child.name != "VisitorChair" || !child.TryGetComponent<Collider>(out var fixture)) continue;
                for (int i = 0; i < Kitchen.I.Seats.Count; ++i)
                    if ((Kitchen.I.Seats[i] - child.position).sqrMagnitude < .03f * .03f)
                    { _chairs.Add(new Chair(fixture, i)); break; }
            }
            // There are also loose chairs across from the guest seats.
            var dressing = kitchen.Find("HallDressing");
            if (dressing != null)
                foreach (Transform child in dressing)
                    if (child.name == "HallChair" && child.position.y < .1f && child.TryGetComponent<Collider>(out var fixture))
                        _chairs.Add(new Chair(fixture, -1));
        }

        static bool Available(Chair chair)
        {
            if (chair == null || chair.Fixture == null || !chair.Fixture.enabled || !chair.At.gameObject.activeInHierarchy) return false;
            if (chair.Table >= 0 && GuestManager.I != null)
                foreach (var guest in GuestManager.I.Guests)
                    if (guest != null && guest.Table == chair.Table) return false;
            return true;
        }

        internal void YieldSeat(int table)
        {
            if (_chair == null || _chair.Table != table) return;
            if (_leisure == Leisure.FindChair) Rest();
            else if (_leisure == Leisure.Sit || _leisure == Leisure.Read) Rise(false);
        }

        // Guests never physically collide with Toby. If a guest would step into
        // his body, pause only that step and let the courier take the open side.
        internal bool BlocksGuest(Guest guest, Vector3 next)
        {
            var at = transform.position;
            if (Mathf.Abs(at.y - next.y) > .65f) return false;
            var offset = next - at; offset.y = 0;
            var prior = guest.transform.position - at; prior.y = 0;
            return offset.sqrMagnitude < TobyHallWalk.GuestGap * TobyHallWalk.GuestGap &&
                offset.sqrMagnitude <= prior.sqrMagnitude + .000001f;
        }

        void Enter(Leisure state)
        {
            _leisure = state; _leisureTime = 0; _walk?.Forget();
        }

        void Rest()
        {
            _chair = null; _pose = TobyPose.Stand; _poseBlend = 0; _goToFire = false;
            Enter(Leisure.Rest);
        }

        void BeginRoam()
        {
            for (int i = 0; i < Patrol.Length; ++i)
            {
                var at = Patrol[_lap++ % Patrol.Length];
                if (!_walk.Standable(at)) continue;
                _patrolGoal = at; Enter(Leisure.Roam); return;
            }
            Rest(); // Original scene fallback: never leave the supported hall floor.
        }

        bool FindChair()
        {
            Chair found = null;
            Vector3 foundApproach = default;
            float best = float.PositiveInfinity;
            foreach (var chair in _chairs)
            {
                if (!Available(chair)) continue;
                var at = chair.At;
                if (!TobyHallWalk.ActorsClear(at.position, at.position)) continue;
                for (int sign = 1; sign >= -1; sign -= 2)
                {
                    // The guest route uses the south side. Prefer the opposite side so
                    // Toby stands clear before the arriving guest even reaches this table.
                    var entry = at.position + at.right * (ChairSide * sign);
                    if (!_walk.Standable(entry) || !TobyHallWalk.ActorsClear(entry, entry)) continue;
                    float score = (entry - transform.position).magnitude + (chair.Table < 0 ? 5f : 0) +
                        (chair == _previousChair ? 3f : 0) + (sign < 0 ? 1.7f : 0);
                    if (score >= best) continue;
                    found = chair; foundApproach = entry; best = score;
                }
            }
            if (found == null) return false;
            _chair = found; _approach = foundApproach; _triedOtherExit = false;
            Enter(Leisure.FindChair);
            return true;
        }

        void Rise(bool warmAfter)
        {
            _goToFire = warmAfter;
            Enter(Leisure.Stand);
        }

        bool StartFireWalk()
        {
            if (Kitchen.I == null || !Kitchen.I.transform.Find("HallDressing/HallHearth") || !_walk.Standable(FireFeet))
                return false;
            _pose = TobyPose.Stand; _poseBlend = 0;
            Enter(Leisure.FindFire);
            return true;
        }

        bool Face(Quaternion heading, float dt)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation, heading, 520f * dt);
            return Quaternion.Angle(heading, transform.rotation) <= 1f;
        }

        void ChairBlend()
        {
            float progress = 1f - Vector3.Distance(transform.position, _chair.At.position) / ChairSide;
            _pose = TobyPose.Read;
            _poseBlend = Mathf.SmoothStep(0, 1, progress);
        }

        bool LeaveChair(float dt, bool urgent)
        {
            if (_chair == null || _chair.Fixture == null) { Rest(); return true; }
            bool exited = _walk.SitStep(_approach, (urgent ? QuickChairStep : ChairStep) * dt, _chair.Fixture);
            ChairBlend();
            if (exited)
            {
                _previousChair = _chair;
                bool warm = _goToFire && !urgent;
                Rest();
                if (warm) StartFireWalk();
                return true;
            }
            // If a real player camps at the exit, the other side can be used.
            if (!_triedOtherExit && _leisureTime > .46f &&
                !TobyHallWalk.ActorsClear(transform.position, _approach))
            {
                var other = _chair.At.position * 2f - _approach;
                _triedOtherExit = true;
                if (_walk.Standable(other) && TobyHallWalk.ActorsClear(transform.position, other)) _approach = other;
            }
            return false;
        }

        // The entire job queue has priority over any leisure activity, even on the
        // first frame of a reservation. Only finishing the physical stand-up takes time.
        bool ReadyForWork(float dt)
        {
            if (_chair != null && _leisure != Leisure.FindChair)
            {
                if (_leisure != Leisure.Stand) Rise(false);
                _leisureTime += dt;
                LeaveChair(dt, true);
                return false; // Resume the service route next frame; only one step per frame.
            }
            if (_poseBlend > 0 && _pose == TobyPose.Warm)
            {
                _poseBlend = Mathf.MoveTowards(_poseBlend, 0, dt * 4.5f);
                if (_poseBlend > 0) return false;
            }
            // Do not clear an active service path again on subsequent frames.
            if (_leisure != Leisure.Rest || _chair != null || _poseBlend > 0 || _pose != TobyPose.Stand) Rest();
            _leisureTime = 0;
            return true;
        }

        void StepLeisure(float dt)
        {
            if (_walk == null) return;
            _leisureTime += dt;
            switch (_leisure)
            {
                case Leisure.Rest:
                    if (_leisureTime >= 1.35f) BeginRoam();
                    break;
                case Leisure.Roam:
                    if (_walk.Walk(_patrolGoal, WalkPace, dt)) Enter(Leisure.Look);
                    else if (_leisureTime > 14f) Rest();
                    break;
                case Leisure.Look:
                    if (_leisureTime < .8f) break;
                    if (_leisureLook != null && FindChair()) break;
                    // If every chair is occupied, keep moving rather than taking anyone's seat.
                    if (_leisureLook == null || !StartFireWalk()) Rest();
                    break;
                case Leisure.FindChair:
                    if (!Available(_chair) || _leisureTime > 12f) { Rest(); break; }
                    if (_walk.Walk(_approach, WalkPace, dt)) Enter(Leisure.Sit);
                    break;
                case Leisure.Sit:
                    if (!Available(_chair) || _leisureTime > 2.1f) { Rise(false); break; }
                    if (!Face(_chair.At.rotation, dt)) break;
                    bool seated = _walk.SitStep(_chair.At.position, ChairStep * dt, _chair.Fixture);
                    ChairBlend();
                    if (seated) { _poseBlend = 1; Enter(Leisure.Read); }
                    break;
                case Leisure.Read:
                    if (!Available(_chair)) Rise(false);
                    else if (_leisureTime >= 8.5f + (_lap % 3) * 1.9f) Rise((_lap & 1) != 0);
                    break;
                case Leisure.Stand:
                    LeaveChair(dt, false);
                    break;
                case Leisure.FindFire:
                    if (_walk.Walk(FireFeet, WalkPace, dt)) Enter(Leisure.Warm);
                    else if (_leisureTime > 13f) Rest();
                    break;
                case Leisure.Warm:
                    if (!Face(Quaternion.Euler(0, 180f, 0), dt)) { _leisureTime = 0; break; }
                    _pose = TobyPose.Warm;
                    _poseBlend = Mathf.MoveTowards(_poseBlend, 1, dt * 1.65f);
                    if (_leisureTime >= 6.4f) Enter(Leisure.CoolHands);
                    break;
                case Leisure.CoolHands:
                    _poseBlend = Mathf.MoveTowards(_poseBlend, 0, dt * 2.25f);
                    if (_poseBlend <= 0) Rest();
                    break;
            }
        }
    }
}
