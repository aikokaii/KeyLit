using System;
using System.Speech.Synthesis;
using System.Speech.AudioFormat;
using System.IO;
namespace KeyLit {
    internal static class SpeechChecks {
        // Optional test. No playback, microphone, network or saved recordings.
        static int Main() {
            int failures=0, tested=0;
            using(var synth=new SpeechSynthesizer()) {
                foreach(var item in synth.GetInstalledVoices()) {
                    if(!item.Enabled || item.VoiceInfo.Culture.TwoLetterISOLanguageName!="en")continue;
                    synth.SelectVoice(item.VoiceInfo.Name);
                    using(var stream=new MemoryStream()) {
                        synth.SetOutputToAudioStream(stream,new SpeechAudioFormatInfo(48000,AudioBitsPerSample.Sixteen,AudioChannel.Mono));
                        synth.Speak("Follow the sound of my voice. Light up the sky when we sing together. Every color dances with the melody.");
                        synth.SetOutputToNull();
                        byte[] pcm=stream.ToArray();
                        foreach(int mix in new[]{0,1,2}) {
                            var d=new Detector {Mode=2};
                            int frames=0,on=0;
                            double brightness=0,maxStep=0,prev=0;
                            for(int n=0;n<pcm.Length/2;n++){
                                double t=n/48000.0,a=t%.5;
                                double kick=.28*Math.Exp(-21*a)*Math.Sin((60*a+.55*(1-Math.Exp(-30*a)))*Math.PI*2);
                                double hat=.042*Math.Exp(-75*(t%.25))*Math.Sin(2*Math.PI*5800*t);
                                double chord=.05*Math.Sin(2*Math.PI*262*t)+.035*Math.Sin(2*Math.PI*330*t)+.026*Math.Sin(2*Math.PI*392*t);
                                double music=mix==0?0:kick+hat+chord;
                                double voice=mix==2?0:BitConverter.ToInt16(pcm,n*2)/32768.0;
                                d.Add(voice+music,voice+music,55);
                                if(n%480==479) {
                                    frames++;
                                    if(d.Level>.15)on++;
                                    brightness+=d.Level;
                                    maxStep=Math.Max(maxStep,Math.Abs(d.Level-prev));
                                    prev=d.Level;
                                }
                            }
                            double fraction=on/(double)frames;
                            Console.WriteLine("{0} {1}: {2:0.0}s lit {3:P1}, average {4:0.00}, accents {5}, max step {6:0.00}",item.VoiceInfo.Name,new[]{"voice","voice with music","music alone"}[mix],frames/100.0,fraction,brightness/frames,d.Beats,maxStep);
                            if(mix==2?(fraction>.05):(fraction<.23 || d.Beats<3 || maxStep>.34))failures++;
                            d.Quiet(48000,55);
                            if(d.Active||d.Level!=0)failures++;
                        }
                        tested++;
                    }
                }
            }
            return tested==0?2:failures;
        }
    }
}
