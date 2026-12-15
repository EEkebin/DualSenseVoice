// Score and synthesis adapted from Cody Collier's NoSpeaker (MIT).
// See notices/NoSpeaker-LICENSE.txt. Stereo rendering for the DualSense.
using System;

static class Score {
    public const int Rate=48000;
    public const double Lead=0.16, Beat=60.0/112, Step=15.0/92;
    public static readonly string[] Lanes={"X.........X..x..","....X.......X...","x.x.x.x.x.x.xxx."};
    public static readonly string[] Roll={"C6","A5","G5","E5","C5","A4"};
    public static readonly double[] Pitch={1046.5,880,783.99,659.26,523.25,440};
    static readonly int[] melody={3,2,1,2,3,4, 3,2,1,0,1,2, 3,4,5,4,3,1};
    static readonly double[] lengths={.5,.5,1,.5,.5,1, .5,.5,.5,.5,1,1, .5,.5,1,.5,.5,2.5};
    const double Tau=2*Math.PI;
    static float[] Track(double length) { return new float[4*(int)((Lead+length+.1)*Rate)]; }
    static void Put(float[] a,int i,double l,double r,int level) {
        int pos=(i+(int)(Lead*Rate))*4;
        a[pos+2]=(float)(Math.Max(-1,Math.Min(1,l))*level/100);
        a[pos+3]=(float)(Math.Max(-1,Math.Min(1,r))*level/100);
    }
    public static double Pulse(double time) {
        if (time<0) return 0;
        double t=time%1.15;
        return t<.28 ? Math.Exp(-t/.08) : .7*Math.Exp(- (t-.28)/.08);
    }
    public static float[] Heart(int level) {
        var a=Track(2.3);
        for(int i=0;i<Rate*2.3;i++) {
            double t=i/(double)Rate, age=t%1.15;
            bool right=age>=.28;
            if (right) age-=.28;
            double v=Pulse(t)*Math.Sin(Tau*(120*age+15.6*(1-Math.Exp(-age/.02))));
            Put(a,i,right?.65*v:v,right?v:.65*v,level);
        }
        return a;
    }
    public static float[] Sweep(int level) {
        var a=Track(6);
        double k=Math.Log(40)/6;
        for(int i=0;i<6*Rate;i++) {
            double t=i/(double)Rate;
            double v=Math.Sin(Tau*100*(Math.Exp(k*t)-1)/k)*Math.Min(1,Math.Min(t,6-t)*40);
            Put(a,i,v,v,level);
        }
        return a;
    }
    public static int Row(double t) {
        if(t<0) return -1;
        for(int j=0;j<melody.Length;j++) {
            t-=lengths[j]*Beat;
            if (t<0) return j%6==5 && t>-.14*lengths[j]*Beat ? -1 : melody[j];
        }
        return -1;
    }
    public static float[] Tune(int level,bool outro=false) {
        int[] sequence=outro ? new[]{5,4,3,1,0,0} : melody;
        double end=0;
        foreach(double n in lengths) end+=n*Beat;
        var a=Track(outro?1.15:end);
        int start=0;
        double phase=0,previous=0;
        for(int j=0;j<sequence.Length;j++) {
            double target=Pitch[sequence[j]], length=outro?(j==5?.65:.08):lengths[j]*Beat;
            int n=(int)(length*Rate), sound=(int)(n*(j%6==5?.86:1));
            for(int k=0;k<sound;k++) {
                double age=k/(double)Rate;
                double from=previous==0?target*.965:previous;
                double f=target*Math.Pow(from/target,Math.Max(0,1-age/.045));
                if(age>.2) f*=1+.013*Math.Min(1,(age-.2)*4)*Math.Sin(Tau*5.8*age);
                phase+=Tau*f/Rate;
                double v=Math.Sin(phase)*Math.Min(1,Math.Min(k,sound-1-k)/300.0);
                if(j==sequence.Length-1) v*=1-age/length;
                Put(a,start+k,j%2==0?v:.78*v,j%2==0?.78*v:v,level);
            }
            previous=j%6==5?0:target;
            start+=n;
        }
        return a;
    }
    public static float[] Groove(int level,float[] voice) {
        var a=Track(64*Step);
        var rng=new Random(92);
        double[] bass={110,87.31,130.81,98};
        for(int i=0;i<64*Step*Rate;i++) {
            double t=i/(double)Rate;
            int step=(int)(t/Step), pos=step%16;
            double age=t-step*Step, bar=t-step/16*16*Step;
            double b=bar-(pos>=8?8:pos>=6?6:0)*Step;
            double freq=bass[step/16];
            double low=.52*Math.Sin(Tau*freq*b)*Math.Min(1,b*140)*Math.Exp(-4*b);
            double kick=Lanes[0][pos]=='.'?0:Math.Sin(Tau*(130*age+15*(1-Math.Exp(-age/.018))))*Math.Exp(-age/.05);
            if (pos==13) kick*=.65;
            double noise=rng.NextDouble()*2-1;
            double snare=Lanes[1][pos]=='.'?0:(.55*noise+.5*Math.Sin(230*Tau*age))*Math.Exp(-age/.037);
            double hat=Lanes[2][pos]=='.'?0:.58*noise*Math.Exp(-age/.012);
            int at=i-(int)(32*Step*Rate);
            bool speaking=at>=0 && at<voice.Length/4;
            double speechL=speaking ? voice[at*4+2]*100/level : 0;
            double speechR=speaking ? voice[at*4+3]*100/level : 0;
            double duck=speaking ? .28 : 1;
            double edge=Math.Min(1,(64*Step-t)*20);
            double l=low+kick+.48*snare+.3*hat;
            double r=.55*low+.65*kick+snare+hat;
            Put(a,i,edge*Math.Tanh(1.3*(l*duck+speechL)),edge*Math.Tanh(1.3*(r*duck+speechR)),level);
        }
        return a;
    }
}
