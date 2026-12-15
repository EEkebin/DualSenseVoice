using System;

// Map speech cues into the band heard on a USB DualSense. The numbers describe
// listening results, not a measured transfer function or an assumed hardware rate.
static class GripVocoder {
    const int Hop=480;
    const double Tau=2*Math.PI, Increment=Tau/Score.Rate;
    const double Low=330, Split=430, Center=450, High=570;

    static double Map(double hz,double from,double to,double lower,double upper) {
        double fraction=Math.Log(hz/from)/Math.Log(to/from);
        return lower+(upper-lower)*Math.Max(0,Math.Min(1,fraction));
    }
    static double Blend(double a,double b,double t) { return a+(b-a)*t; }

    // Narrow noise made of staggered, random-phase partials. Recurrence keeps
    // the oscillators running through pauses without restarting the same hiss.
    sealed class Noise {
        const int Count=16;
        readonly double[] previous=new double[Count], current=new double[Count], factor=new double[Count];
        public Noise(Random random,double lower,double upper) {
            for(int j=0;j<Count;j++) {
                double angle=Tau*random.NextDouble();
                double delta=Increment*Blend(lower,upper,(j+random.NextDouble())/Count);
                previous[j]=Math.Sin(angle-delta);
                current[j]=Math.Sin(angle);
                factor[j]=2*Math.Cos(delta);
            }
        }
        public double Next() {
            double sum=0;
            for(int j=0;j<Count;j++) {
                double value=current[j];
                current[j]=factor[j]*value-previous[j];
                previous[j]=value;
                sum+=value;
            }
            return sum/Math.Sqrt(Count*.5);
        }
    }

    // Keep fast consonant onsets from the original voice. Measure its upper
    // frequencies in 5 ms slices before replacing them with in-band noise.
    static double[] Articulation(float[] source,int first,int last,int frames,bool boost) {
        const int block=Hop/2;
        double[] result=new double[frames*2+1];
        double smooth=0, peak=1e-9;
        for(int i=0;i<frames*2;i++) {
            double sum=0;
            int start=first+i*block;
            for(int n=start;n<=last && n<start+block;n++) {
                double sample=source[n*4+2];
                smooth+=.26*(sample-smooth);
                double high=sample-smooth;
                sum+=high*high;
            }
            result[i+1]=Math.Sqrt(sum/block);
            peak=Math.Max(peak,result[i+1]);
        }
        for(int i=1;i<result.Length;i++) {
            double normalized=result[i]/peak;
            result[i]=normalized<.015 ? 0 : Math.Pow(normalized,boost ? .48 : 1);
        }
        return result;
    }

    public static void Render(Speech.Frame[] frames,float[] source,int first,int last,
                              float[] output,int level,bool boost) {
        foreach(var frame in frames) {
            frame.LeftHz=Map(frame.F1,200,1000,Low,Split);
            frame.RightHz=Map(frame.F2,660,2700,Split,High);
        }
        var articulation=Articulation(source,first,last,frames.Length,boost);
        var seed=new Random(450);
        var noiseL=new Noise(seed,Low,Center);
        var noiseR=new Noise(seed,Center,High);
        int lead=(int)(Score.Lead*Score.Rate);
        double phaseL=0,phaseR=0,carrier=0,pitch=0;
        double peak=0, gain=level/100.0;
        for(int i=0;i<frames.Length;i++) {
            var a=frames[Math.Max(i-1,0)];
            var b=frames[i];
            for(int k=0;k<Hop;k++) {
                int n=i*Hop+k;
                double t=(k+1.0)/Hop;
                double env=Blend(i==0?0:a.Strength,b.Strength,t);
                double voiced=Blend(a.Voiced?1:0,b.Voiced?1:0,t);
                double balance=Blend(a.Mix,b.Mix,t);
                // Continuous phase avoids broadband clicks at pitch boundaries.
                phaseL+=Increment*Blend(a.LeftHz,b.LeftHz,t);
                phaseR+=Increment*Blend(a.RightHz,b.RightHz,t);
                carrier+=Increment*Center;
                // A half-rate pitch contour, capped at 110 Hz, keeps the two
                // principal AM sidebands of the 450 Hz carrier at 340-560 Hz.
                pitch+=Increment*Math.Min(110,.5*Blend(a.F0,b.F0,t));
                double body=.24*(.64+.36*Math.Sin(pitch))*Math.Sin(carrier);
                double left=body+.76*Math.Sqrt(.45+.55*balance)*Math.Sin(phaseL);
                double right=body+.76*Math.Sqrt(1-.55*balance)*Math.Sin(phaseR);
                int j=n/(Hop/2);
                double burst=Blend(articulation[j],articulation[j+1],(n%(Hop/2)+1.0)/(Hop/2));
                double hiss=.52*burst*(1-.93*voiced);
                double ramp=Math.Min(1,Math.Min(n,frames.Length*Hop-1-n)/240.0);
                double l=ramp*(voiced*env*left+hiss*noiseL.Next());
                double r=ramp*(voiced*env*right+hiss*noiseR.Next());
                int at=(n+lead)*4;
                output[at+2]=(float)l;
                output[at+3]=(float)r;
                peak=Math.Max(peak,Math.Max(Math.Abs(l),Math.Abs(r)));
            }
        }
        // One gain for both grips preserves their relative strength. Limit
        // outlying noise peaks without driving either channel past --level.
        double scale=1/Math.Max(.68,Math.Min(1,peak));
        for(int at=lead*4;at<output.Length;at+=4) {
            for(int ch=2;ch<=3;ch++) {
                double v=output[at+ch]*scale;
                output[at+ch]=(float)(gain*Math.Max(-1,Math.Min(1,v)));
            }
        }
    }
}
