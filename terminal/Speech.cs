// Based on NoSpeaker's analysis and two-formant synthesis, MIT, Cody Collier.
// Use peaks of the LPC spectrum instead of solving for complex roots.
using System;

enum VoiceMode { Tuned, Classic, Pcm }

sealed class Speech {
    public class Frame {
        public double F0,F1,F2,Strength,Mix;
        public double LeftHz,RightHz;
        public bool Voiced;
    }
    public float[] Audio;
    public Frame[] Frames;
    public string Text;
    public readonly VoiceMode Mode;
    const double Tau=2*Math.PI;
    const int Win=400,Order=18;

    static double[] Predict(double[] x) {
        var r=new double[Order+1];
        for(int lag=0;lag<=Order;lag++)
            for(int j=lag;j<Win;j++) r[lag]+=x[j]*x[j-lag];
        double e=r[0]*1.0001;
        var a=new double[Order+1];
        a[0]=1;
        for(int i=1;i<=Order && e>1e-14;i++) {
            double sum=r[i];
            for(int j=1;j<i;j++) sum+=a[j]*r[i-j];
            double k=-sum/e;
            for(int j=1;j<=i/2;j++) {
                double left=a[j],right=a[i-j];
                a[j]=left+k*right;
                a[i-j]=right+k*left;
            }
            a[i]=k;
            e*=1-k*k;
        }
        return a;
    }
    static double Power(double[] a,double hz) {
        double phase=Tau*hz/16000,cos=Math.Cos(phase),sin=Math.Sin(phase),re=0,im=0;
        for(int j=Order;j>=0;j--) {
            double tmp=cos*re-sin*im+a[j];
            im=sin*re+cos*im;
            re=tmp;
        }
        return 1/Math.Sqrt(re*re+im*im+1e-12);
    }
    static double Resonance(double[] a,double low,double high,double last) {
        double best=0,frequency=last;
        double prev=Power(a,low-20),here=Power(a,low);
        for(double hz=low;hz<=high;hz+=20) {
            double next=Power(a,hz+20);
            double score=here/(1+Math.Abs(hz-last)/850);
            if (here>prev && here>=next && score>best) { best=score; frequency=hz; }
            prev=here; here=next;
        }
        return Math.Max(low,Math.Min(high,frequency));
    }
    static Frame Analyze(double[] x,Frame prev) {
        double energy=0;
        int crossings=0;
        for(int j=0;j<Win;j++) {
            energy+=x[j]*x[j];
            if (j>0 && (x[j]>=0)!=(x[j-1]>=0)) crossings++;
        }
        var f=new Frame{F0=prev.F0,F1=prev.F1,F2=prev.F2,Strength=Math.Sqrt(energy/Win)};
        if (energy<1e-9) return f;
        double best=0;
        for(int lag=53;lag<=228;lag++) {
            double dot=0,aa=0,bb=0;
            for(int j=lag;j<Win;j++) {
                double l=x[j],r=x[j-lag];
                dot+=l*r; aa+=l*l; bb+=r*r;
            }
            double v=dot/Math.Sqrt(aa*bb+1e-20);
            if (v>best) { best=v; f.F0=Math.Min(250,16000.0/lag); }
        }
        f.Voiced=best>.35 && crossings<88;
        for(int j=Win-1;j>=0;j--)
            x[j]=(x[j]-(j>0?.97*x[j-1]:0))*(.54-.46*Math.Cos(Tau*j/(Win-1)));
        var a=Predict(x);
        f.F1=Resonance(a,200,1000,prev.F1);
        f.F2=Resonance(a,Math.Max(660,f.F1+200),2700,prev.F2);
        double w1=Power(a,f.F1),w2=1.8*Power(a,f.F2);
        f.Mix=w1/(w1+w2);
        return f;
    }
    static double Median(double a,double b,double c) {
        return Math.Max(Math.Min(a,b),Math.Min(Math.Max(a,b),c));
    }
    public Speech(string text,string name,int level,bool low,bool boost,VoiceMode mode) {
        Text=text;
        Mode=mode;
        bool pcm=mode==VoiceMode.Pcm;
        var original=Sound.Voice(text,name,100,low,pcm && boost);
        int first=0,last=original.Length/4-1;
        while(first<last && Math.Abs(original[first*4+2])<.002) first++;
        while(last>first && Math.Abs(original[last*4+2])<.002) last--;
        first=Math.Max(0,first-480);
        last=Math.Min(original.Length/4-1,last+480);
        Frames=new Frame[(last-first)/480+1];
        var prev=new Frame{F0=110,F1=500,F2=1500};
        var x=new double[Win];
        double peak=1e-9;
        for(int i=0;i<Frames.Length;i++) {
            for(int j=0;j<Win;j++) {
                int pos=first+480*i+3*j-360;
                x[j]=pos<0 || pos>=original.Length/4?0:original[4*pos+2];
            }
            prev=Frames[i]=Analyze(x,prev);
            peak=Math.Max(peak,prev.Strength);
        }
        Audio=new float[4*((int)(Score.Lead*48000)+480*Frames.Length+3840)];
        for(int i=0;i<Frames.Length;i++) {
            Frame f=Frames[i], before=Frames[Math.Max(0,i-1)], after=Frames[Math.Min(i+1,Frames.Length-1)];
            f.F0=Median(before.F0,f.F0,after.F0);
            f.F1=Median(before.F1,f.F1,after.F1);
            f.F2=Median(before.F2,f.F2,after.F2);
            double rel=f.Strength/peak;
            f.Strength=rel<.02 ? 0 : Math.Pow(rel,boost ? .30 : 1);
        }
        if (mode==VoiceMode.Tuned) {
            GripVocoder.Render(Frames,original,first,last,Audio,level,boost);
            return;
        }
        var rng=new Random(43);
        double phase=0,period=0,prior=0;
        // Compress syllable levels and lift the average within each pitch cycle.
        // Normalize the soft limiter so the loudest vowels can use the full peak.
        double drive=boost ? 2.25 : 1.65;
        double scale=boost ? 1.0/Math.Tanh(drive) : 1.0;
        for(int i=0;i<Frames.Length;i++) {
            Frame f=Frames[i];
            double hiss=2700+1600*rng.NextDouble();
            for(int k=0;k<480;k++) {
                int index=i*480+k;
                double env=prior+(f.Strength-prior)*(k/480.0);
                phase+=f.F0/48000;
                if(phase>=1) { phase-=1; period=0; }
                double sample;
                if (f.Voiced) {
                    sample=f.Mix*Math.Sin(Tau*period*f.F1)+(1-f.Mix)*Math.Sin(Tau*period*f.F2);
                    sample*=Math.Min(1,(1-phase)*12);
                } else sample=.46*Math.Sin(Tau*hiss*k/48000)+.3*(rng.NextDouble()*2-1);
                period+=1.0/48000;
                double v=env*scale*Math.Tanh(drive*sample);
                if (pcm) {
                    int p=first+index;
                    v=p>last?0:original[4*p+2];
                }
                double ramp=Math.Min(1,Math.Min(index,480*Frames.Length-1-index)/240.0);
                int at=4*((int)(Score.Lead*48000)+index);
                Audio[at+2]=Audio[at+3]=(float)(v*ramp*level/100);
            }
            prior=f.Strength;
        }
    }
}

