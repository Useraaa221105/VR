using UnityEngine;
using UnityEngine.InputSystem;

namespace Podz
{
    /// <summary>Boss-only supporting grip. Reads existing XR controls; does not change XR configuration.</summary>
    [DefaultExecutionOrder(-20)]
    public class DragonFinisher : MonoBehaviour
    {
        public bool DesktopStroke { get; private set; }
        Tool _tool;
        HandController _left;
        Transform _leftParent;
        Pose _leftRest;
        bool _movedLeft;
        float _until;

        public static DragonFinisher BeginDesktop(Tool tool)
        {
            var p = PlayerRig.I;
            if (p == null || p.IsXR || p.Left == null || tool == null || tool.Type != ToolType.Cleaver || tool.Holder != p.Right ||
                p.Left.Held != null || p.Left.ElixirOut || !DIn.Held(Key.LeftShift) || ToolRules.HuntActionsBlocked ||
                DungeonManager.I == null || !DungeonManager.I.InDungeon || DungeonManager.I.Level != 4) return null;
            var f = tool.GetComponent<DragonFinisher>();
            if (f == null) f = tool.gameObject.AddComponent<DragonFinisher>();
            f.EndDesktop();
            f._tool = tool;
            f._left = p.Left;
            var hand = p.Left.transform;
            f._leftParent = hand.parent;
            f._leftRest = new Pose(hand.localPosition, hand.localRotation);
            f.DesktopStroke = true;
            f._until = Time.time + .8f;
            return f;
        }

        public void EndDesktop()
        {
            DesktopStroke = false;
            if (_movedLeft && _left != null && _left.Held == null && !_left.ElixirOut &&
                _left.transform.parent == _leftParent)
                _left.transform.SetLocalPositionAndRotation(_leftRest.position, _leftRest.rotation);
            _movedLeft = false;
            _left = null;
            _leftParent = null;
            _tool = null;
        }

        void OnDisable() => EndDesktop();

        void LateUpdate()
        {
            if (!DesktopStroke) return;
            var p = PlayerRig.I;
            if (p == null || p.IsXR || _left == null || _left.Held != null || _left.ElixirOut ||
                _left.transform.parent != _leftParent || _tool == null || _tool.Holder != p.Right ||
                ToolRules.HuntActionsBlocked || Time.time > _until)
            {
                EndDesktop();
                return;
            }
            _left.transform.SetPositionAndRotation(_tool.transform.TransformPoint(new Vector3(-.055f, 0, -.035f)), _tool.transform.rotation);
            _movedLeft = true;
        }
        public static bool TwoHands(HitInfo hit)
        {
            var p=PlayerRig.I;var tool=hit.Tool;
            if(p==null || tool==null || tool.Holder==null)return false;
            var other = tool.Holder == p.Right ? p.Left : tool.Holder == p.Left ? p.Right : null;
            if (other == null || other.Held != null || other.ElixirOut) return false;
            if(!p.IsXR)
            {
                var f=tool.GetComponent<DragonFinisher>();
                return f != null && f.DesktopStroke && f._left == other && Time.time <= f._until;
            }
            // Same handle/range and tracking requirement as the normal two-hand transfer.
            return other.CanSupport(tool) && XRIn.Grip(other.Node) > .6f;
        }
        public static bool ForwardThrust(HitInfo hit,Vector3 target)
        {
            if(hit.Tool==null || hit.Speed<2 || !hit.Edge)return false;
            var blade=hit.Tool.transform.forward;
            var toTarget=(target-hit.Tool.transform.position).normalized;
            return Vector3.Dot(hit.Dir,blade)>.75f && Vector3.Dot(hit.Dir,toTarget)>.65f;
        }
    }
}