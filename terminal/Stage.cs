// Terminal layout, ASCII artwork and scene sequence adapted from NoSpeaker.
// Copyright (c) 2026 Cody Collier. See notices/NoSpeaker-LICENSE.txt.
using System;
using System.Text;
using System.Runtime.InteropServices;

sealed class Stage : IDisposable {
    const string Esc="\x1b[";
    readonly char[,] chars=new char[24,80];
    readonly byte[,] shades=new byte[24,80];
    readonly string[] palette;
    readonly string paper;
    readonly Encoding original;
    readonly IntPtr handle;
    readonly uint saved;
    int left,top;
    [DllImport("kernel32.dll")] static extern IntPtr GetStdHandle(int n);
    [DllImport("kernel32.dll")] static extern bool GetConsoleMode(IntPtr h,out uint mode);
    [DllImport("kernel32.dll")] static extern bool SetConsoleMode(IntPtr h,uint mode);
    static readonly string[] logo={
    "    _   __ ____      _____  ____   ______ ___     __ __  ______ ____",
    "   / | / // __ \\    / ___/ / __ \\ / ____//   |   / //_/ / ____// __ \\",
    "  /  |/ // / / /    \\__ \\ / /_/ // __/  / /| |  / ,<   / __/  / /_/ /",
    " / /|  // /_/ /    ___/ // ____// /___ / ___ | / /| | / /___ / _, _/",
    "/_/ |_/ \\____/    /____//_/    /_____//_/  |_|/_/ |_|/_____//_/ |_|",
    };
    static readonly string[][] digits={
        new[]{"   ____ ", "  / __ \\", " / / / /", "/ /_/ / ", "\\____/  "},
        new[]{"   ___", "  <  /", "  / / ", " / /  ", "/_/   "},
        new[]{"   ___ ", "  |__ \\", "  __/ /", " / __/ ", "/____/ "},
        new[]{"   _____", "  |__  /", "   /_ < ", " ___/ / ", "/____/  "},
        new[]{"   __ __", "  / // /", " / // /_", "/__  __/", "  /_/   "},
        new[]{"    ______", "   / ____/", "  /___ \\  ", " ____/ /  ", "/_____/   "},
        new[]{"   _____", "  / ___/", " / __ \\ ", "/ /_/ / ", "\\____/  "},
        new[]{" _____", "/__  /", "  / / ", " / /  ", "/_/   "},
        new[]{"   ____ ", "  ( __ )", " / __  |", "/ /_/ / ", "\\____/  "},
        new[]{"   ____ ", "  / __ \\", " / /_/ /", " \\__, / ", "/____/  "},
        new[]{"    __  __", "   / / / /", "  / /_/ / ", " / __  /  ", "/_/ /_/   "},
        new[]{"      ", " ____ ", "/_  / ", " / /_ ", "/___/ "},
    };
    public Stage(bool dark) {
        if (Environment.OSVersion.Platform==PlatformID.Win32NT) {
            handle=GetStdHandle(-11);
            if (!GetConsoleMode(handle,out saved) || !SetConsoleMode(handle,saved|4))
                throw new Exception("Use Windows Terminal or run with --plain.");
        }
        original=Console.OutputEncoding;
        Console.OutputEncoding=new UTF8Encoding(false);
        string ink=dark?"255;255;255":"12;12;12", bg=dark?"0;0;0":"246;245;241";
        paper=Esc+"48;2;"+bg+"m";
        palette=new[]{Esc+"22;38;2;"+(dark?"150;150;150":"108;108;106")+"m"+paper,
            Esc+"22;38;2;"+ink+"m"+paper,Esc+"1;38;2;"+ink+"m"+paper,
            Esc+"1;38;2;"+bg+"m"+Esc+"48;2;"+ink+"m"};
        Console.Write(Esc+"?1049h"+Esc+"?25l"+Esc+"?7l"+paper+Esc+"2J");
    }
    public void Dispose() {
        Console.Write(Esc+"0m"+Esc+"?7h"+Esc+"?25h"+Esc+"?1049l");
        Console.OutputEncoding=original;
        if (handle!=IntPtr.Zero) SetConsoleMode(handle,saved);
    }
    public static string Bar(double v,int width) {
        int n=(int)Math.Round(Math.Max(0,Math.Min(1,v))*width);
        return new string('=',n)+new string('.',width-n);
    }
    public void Put(int x,int y,string s,int tone=1) {
        for(int i=0;i<s.Length;i++,x++) if(x>=0 && x<80 && y>=0 && y<24) {
            chars[y,x]=char.IsControl(s[i])?' ':s[i]; shades[y,x]=(byte)tone;
        }
    }
    public void Center(int y,string s,int tone=1) { Put((80-s.Length)/2,y,s,tone); }
    public void Clear() {
        Array.Clear(chars,0,chars.Length); Array.Clear(shades,0,shades.Length);
    }
    public void Begin(int part,string title,double time,int level,string hint) {
        Clear();
        Center(0,new string('─',69),0);
        Center(0,"  EEkebin presents  ",2);
        for(int i=0;i<logo.Length;i++) Put(5,2+i,logo[i],2);
        Put(5,8,"haptic voice synthesis  "+new string('─',28)+"  DualSense Voice",0);
        Put(1,21," "+part.ToString("00")+"/10 ",3);
        Put(9,21,title,2);
        Put(26,21,"grips   "+level+"%",1);
        Put(57,21," SPEAKER CHANNELS  0 ",3);
        Put(2,22,hint,0);
        string ticker="   //   DUALSENSE VOICE   +   USB 48 kHz   +   LEFT GRIP 03   +   RIGHT GRIP 04   +   github.com/EEkebin/DualSenseVoice";
        int start=(int)(time*10)%ticker.Length;
        Put(0,23,(ticker+ticker).Substring(start,80),0);
    }
    public void Flush() {
        int x=Math.Max(0,(Console.WindowWidth-80)/2),y=Math.Max(0,(Console.WindowHeight-24)/2);
        var b=new StringBuilder();
        if (x!=left || y!=top) b.Append(paper+Esc+"2J");
        left=x; top=y;
        int last=-1;
        for(int row=0;row<24;row++) {
            b.Append(Esc).Append(top+row+1).Append(';').Append(left+1).Append('H');
            for(int col=0;col<80;col++) {
                int style=shades[row,col];
                if (style!=last) b.Append(palette[style]);
                last=style;
                b.Append(chars[row,col]==0?' ':chars[row,col]);
            }
        }
        Console.Write(b.ToString());
    }
    public void Frequency(int frequency,int row) {
        string label=frequency+" Hz";
        for(int y=0;y<5;y++) {
            string line="";
            foreach(char c in label) line+=(c==32 ? "   " : digits["0123456789Hz".IndexOf(c)][y]);
            Center(row+y,line,2);
        }
    }
    public void Sweep(double t) {
        double p=Math.Max(0,Math.Min(1,t/6));
        Frequency((int)Math.Round(100*Math.Pow(40,p)),10);
        for(int x=0;x<76;x++) {
            double v=Math.Sin(2*Math.PI*(1+22*p)*x/76-t*12);
            Put(x+2,16,"_.-~^"[(int)((1+v)*2.49)].ToString(),2);
        }
        Put(3+(int)(p*73),17,"v",2);
        Put(3,18,new string('-',74),0);
        foreach(int hz in new[]{100,250,500,1000,2000,4000}) {
            int x=3+(int)(73*Math.Log(hz/100.0)/Math.Log(40));
            Put(x,18,"+"); Put(x-1,19,hz>=1000?hz/1000+"k":hz.ToString());
        }
    }
    public void Melody(double t) {
        int row=Score.Row(t);
        for(int i=0;i<6;i++) {
            Put(2,10+i,Score.Roll[i],row==i?2:0);
            Put(6,10+i,new string('·',62),0);
        }
        for(int k=0;k<62;k++) {
            int past=Score.Row(t-(61-k)*.05);
            if(past>=0) Put(6+k,10+past,k==61?"o":"=",k==61?3:1);
        }
        if(row>=0) { Put(70,11,"> "+Score.Roll[row],2); Put(70,12,Math.Round(Score.Pitch[row])+" Hz"); }
        Center(17,"112 bpm   /   left and right grips");
        Center(18,"scoops  ·  glides  ·  vibrato",0);
    }
    public void Beat(double t,Speech rap) {
        int n=(int)(Math.Max(0,t)/Score.Step),step=n%16;
        string[] labels={"KICK","SNARE","HAT"};
        for(int k=0;k<3;k++) {
            int x=4+25*k;
            string pattern=Score.Lanes[k];
            int style=t>=0 && pattern[step]!='.' && t%Score.Step<.115 ? 3 : 1;
            Put(x,10,"+--------------------+",style);
            Put(x,11,"|"+labels[k].PadLeft(12).PadRight(20)+"|",style);
            Put(x,12,"+--------------------+",style);
            Put(8,14+k,labels[k].Substring(0,1),2);
            for(int j=0;j<16;j++) Put(11+4*j,14+k," "+pattern[j]+" ",step==j?3:pattern[j]=='.'?0:2);
        }
        if(n>=32) Caption(rap,t-32*Score.Step,18);
        else Center(19,"92 bpm   /   bar "+(1+n/16)+" of 4   /   kick, snare, hats and bass",0);
    }
    void Caption(Speech speech,double t,int y) {
        string text=speech.Text;
        string visible=text.Substring(0,(int)(text.Length*Math.Max(0,Math.Min(1,t*115/speech.Frames.Length))));
        Center(y,visible.Length<71?visible:visible.Substring(0,70),2);
        if(visible.Length>70) Center(y+1,visible.Substring(70),2);
    }
    public void Talk(Speech speech,double t) {
        Put(5,10,"» SPEAKING",2); Caption(speech,t,11);
        int index=(int)(t*100);
        var f=t>=0 && index<speech.Frames.Length?speech.Frames[index]:new Speech.Frame();
        if(speech.Mode==VoiceMode.Tuned) {
            Put(44,10,"TUNED GRIPS   /   330-570 Hz",0);
            bool active=f.Strength>0 && f.Voiced;
            Put(6,14,"L   "+Bar(active?(f.LeftHz-330)/100:0,44)+"   "+(active?Math.Round(f.LeftHz)+" Hz":"---"),2);
            Put(6,15,"R   "+Bar(active?(f.RightHz-430)/140:0,44)+"   "+(active?Math.Round(f.RightHz)+" Hz":"---"),2);
            Put(6,16,"AM  "+Bar(active?Math.Min(110,f.F0*.5)/110:0,44)+"   450 Hz carrier",1);
            Put(6,18,new string('-',67),0);
            if(active) {
                Put(6+(int)Math.Round((f.LeftHz-330)*66/240),18,"L",3);
                Put(6+(int)Math.Round((f.RightHz-330)*66/240),18,"R",3);
            } else if(f.Strength>0) Center(18,"  CONSONANT BURST  ",3);
            Put(5,19,"330",0); Put(38,19,"450",0); Put(71,19,"570",0);
            return;
        }
        double[] freq={f.F0,f.F1,f.F2},limit={260,1000,2800};
        for(int k=0;k<3;k++) {
            double hz=f.Voiced && f.Strength>0?freq[k]:0;
            Put(6,14+k,"F"+k+"  "+Bar(hz/limit[k],50)+Math.Round(hz).ToString().PadLeft(6)+" Hz");
        }
        for(int i=0;i<74;i++) {
            double hz=100*Math.Pow(40,i/73.0),v=0;
            if(f.Voiced) for(int j=1;j<=2;j++) v+=Math.Exp(-Math.Pow(Math.Log(hz/freq[j])/.12,2));
            Put(3+i,18,".:-=+*#%@"[(int)Math.Min(8,v*f.Strength*10)].ToString(),2);
        }
        Put(3,19,new string('-',74),0); Put(3,20,"100"); Put(49,20,"1k"); Put(74,20,"4k");
    }
}


