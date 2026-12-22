using System;
using Podz;
using UnityEngine;

static class BoardMotionCheck
{
    static int n;
    static void Check(bool ok, string msg)
    {
        if (!ok) throw new Exception("FAILED " + msg);
        n++; Console.WriteLine("PASS " + msg);
    }
    static float Up(double angle) => (float)Math.Cos(angle * Math.PI / 180);
    static KitchenLoad Part(float x = 0, float z = 0) =>
        new KitchenLoad { Local = new Pose(new Vector3(x, .042f, z), Quaternion.identity), Extents = new Vector3(.021f, .023f, .03f) };
    static void Main()
    {
        foreach (var theta in new double[] { 0, 12, 30, 49.99, 50, 50.01, 75, 90, 180 })
            Check(KitchenBoard.Tilted(Up(theta)) == (theta >= 50), "release angle " + theta);
        Check(KitchenBoard.NearRim(new Vector3(.3f,.02f,0)), "right edge can be held");
        Check(KitchenBoard.NearRim(new Vector3(-.3f,.04f,.2f)), "left corner can be held");
        Check(KitchenBoard.NearRim(new Vector3(0,.01f,-.2f)), "open edge can be held");
        Check(!KitchenBoard.NearRim(Vector3.zero), "centre belongs to food, not the board");
        Check(!KitchenBoard.NearRim(new Vector3(.3f,.14f,0)), "hovering above the rim cannot steal grip");
        Check(!KitchenBoard.NearRim(new Vector3(.3f,-.08f,0)), "no grab through the solid worktop");
        Check(!KitchenBoard.NearRim(new Vector3(.36f,0,.26f)), "diagonal beyond corner cannot attach");
        Check(!KitchenBoard.NearRim(new Vector3(.5f,0,.2f)), "no remote grab");
        var along = Vector3.forward * .015f;
        Check(KitchenLadle.ScoopMotion(along, along), "deliberate horizontal ladle scoop");
        Check(KitchenLadle.ScoopMotion(Vector3.up*.01f,Vector3.up*.01f), "deliberate upward ladle scoop");
        Check(!KitchenLadle.ScoopMotion(along,Vector3.zero), "walking a stationary ladle does not scoop");
        Check(!KitchenLadle.ScoopMotion(Vector3.zero,along), "board and ladle stroked together do not scoop");
        Check(!KitchenLadle.ScoopMotion(along,-along), "opposite movement is not a scoop");
        Check(!KitchenLadle.ScoopMotion(along,Vector3.right*.02f), "perpendicular hand travel is not a scoop");
        Check(!KitchenLadle.ScoopMotion(Vector3.down*.02f,Vector3.down*.02f), "straight downward poke is not a scoop");
        Check(!KitchenLadle.ScoopMotion(along*.025f,along*.025f), "submillimetre ladle jitter ignored");
        Check(!KitchenLadle.ScoopMotion(along,along*16), "hand tracking jump ignored");
        Check(!KitchenLadle.ScoopMotion(along*16,along), "board tracking jump ignored");
        var swipe = new Vector3(0, 0, -.013f);
        var d = swipe;
        Check(!KitchenBoard.SwipeMotion(.045f, Vector3.zero, ref d), "board moves under static hand");
        d = Vector3.zero;
        Check(!KitchenBoard.SwipeMotion(.045f, swipe, ref d), "both hands moving together");
        d = swipe * .1f;
        Check(!KitchenBoard.SwipeMotion(.045f, d, ref d), "tracking jitter");
        d = swipe;
        Check(!KitchenBoard.SwipeMotion(.045f, -d, ref d), "motion opposite to sweep");
        d = Vector3.down * .05f;
        Check(!KitchenBoard.SwipeMotion(.045f, d, ref d), "vertical palm movement");
        d = swipe * 16f;
        Check(!KitchenBoard.SwipeMotion(.045f, d, ref d), "tracking jump");
        d = swipe;
        Check(!KitchenBoard.SwipeMotion(.22f, d, ref d), "palm too high");
        d = swipe;
        Check(!KitchenBoard.SwipeMotion(-.06f, d, ref d), "palm under board");
        d = swipe * 3;
        Check(KitchenBoard.SwipeMotion(.045f, swipe, ref d) && Math.Abs(d.z - swipe.z) < .00001f, "limit relative speed to hand speed");
        var p = Part(); var adjacent = Part(.14f);
        var palm = new Vector3(0,.045f,.13f);
        bool released = false, neighbor = false;
        for (int i=0;i<33;i++) {
            d = swipe;
            if (KitchenBoard.SwipeMotion(palm.y, swipe, ref d)) {
                if (p.Touched(palm, d, Vector3.one * .044f) && KitchenBoard.Push(ref p, d)) {released = true; break;}
                if (adjacent.Touched(palm,d, Vector3.one * .044f)) neighbor = true;
            }
            palm += swipe;
        }
        Check(released && p.Local.position.z <= -.2f, "continuous swipe across open edge");
        Check(!neighbor, "untouched neighboring piece stays");
        var right = Part(.27f, .1f);
        Check(!KitchenBoard.Push(ref right, Vector3.right * .03f) && right.Local.position.x <= .28f, "right rim retains pieces");
        var rear = Part(.03f, .16f);
        Check(!KitchenBoard.Push(ref rear, Vector3.forward * .03f) && rear.Local.position.z <= .171f, "back rim retains pieces");
        Check(!Part().Touched(new Vector3(0, .04f, -.03f),swipe, Vector3.one * .044f), "hand moving away");
        var row = new System.Collections.Generic.List<KitchenLoad> { Part(0,-.126f), Part(0,-.063f), Part(), Part(.14f,0), Part(.18f,-.063f) };
        var indexes = new System.Collections.Generic.List<int>(5);
        KitchenBoard.FindPushed(row, indexes, new Vector3(0,.044f,.071f), swipe);
        Check(indexes.Count == 3 && row[0].Pushed && row[1].Pushed && row[2].Pushed, "sweep moves three touching pieces in reverse order");
        Check(!row[3].Pushed && !row[4].Pushed, "neighboring row stays still");
        var separated = new System.Collections.Generic.List<KitchenLoad> { Part(), Part(0,-.085f), Part(0, -.16f) };
        KitchenBoard.FindPushed(separated, indexes, new Vector3(0,.044f,.071f), swipe);
        Check(indexes.Count==1 && separated[0].Pushed, "no push across air gap");
        var dish = new System.Collections.Generic.List<KitchenLoad>(3);
        var tiny = Vector3.one * .01f;
        Check(!KitchenLadle.Fit(dish, Vector3.zero, Vector3.one * .043f, out _, out _), "oversized pieces stay put");
        Check(!KitchenLadle.Fit(dish, Vector3.forward * .042f, tiny, out _, out _), "outside ladle mouth");
        Check(!KitchenLadle.Fit(dish, Vector3.up * .055f, tiny, out _, out _), "above ladle mouth");
        Check(!KitchenLadle.Fit(dish, Vector3.down * .030f, tiny, out _, out _), "below ladle bowl");
        for (int i=0; i<3; i++) {
            Check(KitchenLadle.Fit(dish, Vector3.zero, tiny, out var pos, out var radius), "fit tiny piece #" + (i+1));
            foreach (var prev in dish) Check((pos-prev.Local.position).magnitude >= radius + prev.Extents.x, "no overlap in bowl");
            dish.Add(new KitchenLoad { Local = new Pose(pos,Quaternion.identity), Extents = tiny });
        }
        Check(!KitchenLadle.Fit(dish, Vector3.zero, tiny, out _, out _), "ladle capacity");
        Console.WriteLine("TOTAL " + n);
    }
}
