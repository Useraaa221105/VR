#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;
namespace Podz.EditorLab
{
    // Test-only capture of actual Unity AudioListener output, not synthetic narration.
    public sealed class LabAudioTap:MonoBehaviour
    {
        readonly object gate=new object();
        MemoryStream stream;byte[] bytes;int channels,rate;
        double squared;long sampleCount;DateTime first;
        public void Begin(){lock(gate){stream=new MemoryStream();rate=AudioSettings.outputSampleRate;}}
        void OnAudioFilterRead(float[] data,int count)
        {
            lock(gate)
            {
                if(stream==null||count<=0||stream.Length>=64*1024*1024)return;
                if(channels==0){channels=count;first=DateTime.UtcNow;}
                if(channels!=count)return;
                int n=data.Length*4;if(bytes==null||bytes.Length<n)bytes=new byte[n];
                Buffer.BlockCopy(data,0,bytes,0,n);stream.Write(bytes,0,n);
                foreach(float v in data){squared+=v*v;sampleCount++;}
            }
        }
        public string Finish(string path)
        {
            lock(gate)
            {
                if(stream==null)return "FAIL: no AudioListener callback";
                var data=stream.ToArray();stream.Dispose();stream=null;
                double rms=sampleCount>0?Math.Sqrt(squared/sampleCount):0;
                if(data.Length==0||channels==0||rate<=0)return "FAIL: no AudioListener samples";
                using(var w=new BinaryWriter(File.Create(path)))
                {
                    void Tag(string s)=>w.Write(System.Text.Encoding.ASCII.GetBytes(s));
                    Tag("RIFF");w.Write(36+data.Length);Tag("WAVE");Tag("fmt ");w.Write(16);w.Write((short)3);w.Write((short)channels);w.Write(rate);w.Write(rate*channels*4);w.Write((short)(channels*4));w.Write((short)32);Tag("data");w.Write(data.Length);w.Write(data);
                }
                File.WriteAllText(path+".start.txt",first.ToString("O"));
                return (rms>0.00005?"PASS":"FAIL")+ $": samples={sampleCount}, channels={channels}, RMS={rms:F6}, first={first:O}";
            }
        }
    }
}
#endif
