using System;
using UnityEditor;
using UnityEngine;

namespace Podz.EditorTools
{
    public static class PreparedFixedFortressAuthor
    {
        [MenuItem("Podz/Fortress/Arm exact fixed capture")]
        public static void Arm()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Arm capture in idle Edit Mode.");
            SessionState.SetBool("Podz.CaptureFixedFortress",true);
        }

        [MenuItem("Podz/Fortress/Save exact fixed capture")]
        public static void Save() => Debug.Log(PreparedFixedFortress.CaptureCurrent());

        [MenuItem("Podz/Fortress/Disarm exact fixed capture")]
        public static void Disarm() => SessionState.EraseBool("Podz.CaptureFixedFortress");
    }
}
