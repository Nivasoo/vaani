using System; using System.Collections.Generic; using System.IO; using System.Linq; using Vaani;
class T { static byte[] Wav(string f){ var b=File.ReadAllBytes(f); int i=12; while(BitConverter.ToInt32(b,i)!=0x61746164) i+=8+BitConverter.ToInt32(b,i+4); return b.Skip(i+8).ToArray(); }
 static string Who(string f){var n=Path.GetFileName(f); return n.StartsWith("speaker")?n.Substring(0,8)+n.Substring(10,3):n.Substring(0,n.IndexOf('-'));}
 static byte[] Pad(byte[] w){ var r=new Random(1); var l=new List<byte>(); Action<int> q=ms=>{ for(int i=0;i<ms*16;i++) l.AddRange(BitConverter.GetBytes((short)r.Next(-60,60))); }; q(800); l.AddRange(w); q(1200); return l.ToArray(); }
 static byte[] Noise(byte[] w,double db){ var r=new Random(7); double rms=VoiceGate.Loudness(w)*Math.Pow(10,-db/20), last=0; var o=new byte[w.Length]; for(int i=0;i+1<w.Length;i+=2){ last=0.95*last+(r.NextDouble()*2-1); int v=(int)(BitConverter.ToInt16(w,i)+last*rms*0.55); BitConverter.GetBytes((short)Math.Max(-32768,Math.Min(32767,v))).CopyTo(o,i);} return o; }
 static void Main(string[] a){ VadModel vad=a.Length>2?new VadModel(a[2]):null; double db=a.Length>3?double.Parse(a[3]):99; using(var v=new VoicePrint(a[0])){ var fs=Directory.GetFiles(a[1],"*.wav",SearchOption.AllDirectories).ToList();
  foreach(double t in new[]{0.35}) foreach(double cut in new[]{0.8,1.5,99.0}){ int own=0,ownOk=0,oth=0,othLeak=0; double kept=0;
   foreach(var g in fs.GroupBy(Who)) foreach(var hold in g){ var me=VoicePrint.Average(g.Where(x=>x!=hold).Select(x=>v.Of(Wav(x)))); if(me==null) continue;
    foreach(var f in fs){ if(f!=hold&&Who(f)==g.Key) continue; var w=Wav(f); if(cut<50){ int s=Math.Min(w.Length-2,16000); w=w.Skip(s).Take((int)(cut*32000)).ToArray(); }
     var p=Pad(w); if(db<90) p=Noise(p,db); if(vad!=null) vad.Reset(); var gate=new VoiceGate(x=>VoicePrint.Match(me,v.Of(x))){Threshold=t}; if(vad!=null) gate.IsSpeech=vad.Speech; long inn=0,outt=0,len=0;
     for(int i=0;i+2560<=p.Length;i+=2560){ var c=p.Skip(i).Take(2560).ToArray(); if(VoiceGate.Loudness(c)>300) inn++; foreach(var o in gate.Push(c)){ len+=o.Length; if(VoiceGate.Loudness(o)>1) outt++; } }
     if(len<p.Length-2560*36) throw new Exception("timing lost "+len+" "+p.Length);
     if(f==hold){own++; if(outt>0)ownOk++; kept+=Math.Min(1,(double)outt/Math.Max(1,inn));} else {oth++; if(outt>0) othLeak++;} } }
   Console.WriteLine("t="+t+" clip="+(cut<50?cut+"s":"full")+" owner heard "+ownOk+"/"+own+" (sound kept "+(100*kept/own).ToString("0")+"%)  others leaked "+othLeak+"/"+oth); } } } }
