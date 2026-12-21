using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Diagnostics;
using Microsoft.Win32;
using System.Threading;
using System.Reflection;

[assembly: AssemblyTitle("G6 Colours")]
[assembly: AssemblyVersion("5.4.0.0")]
[assembly: AssemblyDescription("Smooth single-zone colour fades for GIGABYTE G6 KF")]

class G6 : Form {
    [DllImport("advapi32.dll")] static extern int WmiOpenBlock(ref Guid id, uint access, out IntPtr h);
    [DllImport("advapi32.dll")] static extern int WmiCloseBlock(IntPtr h);
    [DllImport("advapi32.dll", ExactSpelling=true, CharSet=CharSet.Unicode)]
    static extern int WmiExecuteMethodW(IntPtr h, string device, uint method, uint size,
        ref uint data, ref uint capacity, [Out] byte[] output);

    static IntPtr handle;
    static int sent, last = -1;
    static bool background;
    bool reported;
    readonly System.Collections.Generic.HashSet<int> reached=new System.Collections.Generic.HashSet<int>();
    bool verified;
    void ReportStartup() {
        if(!background || reported || (sent<25 && applied>0 && active.Length>1))return;
        reported=true;
        try {
            Registry.SetValue(Settings,"StartupStatus",Process.GetCurrentProcess().Id+"|"+times[slider.Value]+"|"+effects[modeId]+"|"+sent+"|"+applied+"%",RegistryValueKind.String);
        } catch { }
    }
    static readonly int[] palette = {
        0x408080, 0x00cad8, 0x0050ff, 0x8324ff, 0xff0088,
        0xff1800, 0xffa000, 0x69e000, 0x00d478
    };

    static uint Encode(int rgb) {
        return 0xf0000000u | ((uint)(rgb & 255) << 16) | ((uint)rgb >> 8);
    }
    static byte[] Execute(uint method, uint data) {
        uint count = 512;
        byte[] bytes = new byte[count];
        int error = WmiExecuteMethodW(handle, @"ACPI\PNP0C14\0_0", method, 4, ref data, ref count, bytes);
        if (error != 0) throw new System.ComponentModel.Win32Exception(error);
        Array.Resize(ref bytes, (int)count);
        return bytes;
    }
    static void Set(int rgb) {
        if (rgb == last) return;
        Execute(0x67, Encode(rgb));
        last = rgb;
        sent++;
    }
    static void Check() {
        string key = @"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS";
        if ((string)Registry.GetValue(key,"SystemProductName","") != "G6 KF" ||
            (string)Registry.GetValue(key,"SystemManufacturer","") != "GIGABYTE" ||
            (string)Registry.GetValue(key,"BIOSVersion","") != "FD12")
            throw new Exception("Requires GIGABYTE G6 KF with BIOS FD12.");
        Guid id = new Guid("ABBC0F6D-8EA1-11D1-00A0-C90629100000");
        int result = WmiOpenBlock(ref id, 16, out handle);
        if (result != 0) throw new System.ComponentModel.Win32Exception(result);
        byte[] specs = Execute(13, 0);
        if (specs.Length < 16 || specs[15] != 6)
            throw new Exception("Single-zone RGB hardware was not confirmed. No colours sent.");
    }

    // Ease both ends of a fade so the direction can change without a sudden jump.
    static int Blend(int a, int b, double t) {
        return Mix(a,b,t*t*(3-2*t));
    }
    static int Mix(int a,int b,double f) {
        int rgb = 0;
        for (int shift=0; shift<=16; shift+=8) {
            int x = (a >> shift) & 255, y = (b >> shift) & 255;
            rgb |= (int)Math.Round(x + (y-x)*f) << shift;
        }
        return rgb;
    }
    static int Frame(int a, int b, double t, bool dim) {
        if (!dim) return Blend(a,b,t);
        return t < 0.5 ? Blend(a,0,t*2) : Blend(0,b,t*2-1);
    }
    static int SelfTest() {
        if (Encode(0x123456) != 0xf0561234u || Encode(0xff0000) != 0xf000ff00u ||
            Encode(0x00ff00) != 0xf00000ffu || Encode(0xff) != 0xf0ff0000u) return 1;
        foreach (bool dim in new bool[]{false,true}) {
            for (int i=0; i<palette.Length; ++i) {
                int a=palette[i], b=palette[(i+1)%palette.Length], prev=a;
                if (Frame(a,b,0,dim)!=a || Frame(a,b,1,dim)!=b) return 2;
                if ((Frame(a,b,0.5,dim)==0)!=dim) return 3;
                for (int j=1; j<=30; ++j) {
                    int rgb=Frame(a,b,j/30.0,dim);
                    for (int k=0; k<=16; k+=8)
                        if (Math.Abs(((rgb>>k)&255)-((prev>>k)&255)) > (dim?26:13)) return 4;
                    prev=rgb;
                }
            }
        }
        return 0;
    }

    // Shorter durations are farther right on the slider.
    static readonly int[] times={30000,20000,15000,10000,8000,6000,5000,4000,3500,3000,2500,2000,1750,1500,1250,1100,1000,900,800,700,600,550,500,450,400,350,300,250};
    static string Settings=@"HKEY_CURRENT_USER\Software\G6Colours";
    const string LockName=@"Local\G6ColoursFD12";
    readonly bool live;
    readonly TrackBar slider=new TrackBar();
    readonly Label tempo=new Label(), note=new Label();
    sealed class Strip : Control {
        public Strip(){DoubleBuffered=true;ResizeRedraw=true;}
    }
    readonly Strip sample=new Strip();
    readonly Button slower=new Button(), faster=new Button(), primary=new Button();
    readonly ComboBox effect=new ComboBox();
    readonly ToolStripMenuItem presets=new ToolStripMenuItem("Effects");
    readonly Random random=new Random();
    static readonly string[] effects={"Crossfade","Fade out and switch","Rainbow","Aurora","Sunset","Ocean","Breathing","Random fade","Colour flow"};
    static readonly int[][] themes={
        palette, palette,
        new int[]{0xff0000,0xff7800,0xffec00,0x66ff00,0x00ff52,0x00eeff,0x006aff,0x3500ff,0xbd00ff,0xff006a},
        new int[]{0x22ff42,0x00f497,0x20ebff,0x2224ff,0xb634fb,0xff0080,0xffb342},
        new int[]{0x4211ff,0xb500ff,0xff0073,0xff2210,0xff8a00,0xffef21,0xff7848,0xff159e},
        new int[]{0x0829ff,0x00eaff,0x00ff69,0xffdd57,0xff5341,0xfe128b,0x961aff,0x008aff},
        new int[]{0xff005e,0xff8400,0xffed00,0x00ff42,0x00eaff,0x224bff,0xb020ff},
        palette,
        new int[]{0xff003c,0xff7400,0xffef00,0x00ff36,0x00eeff,0x006aff,0x5f00ff,0xff00cf}
    };
    int modeId;
    static readonly int[] chips={
        0xff0020,0xff6500,0xffbe00,0xfff900,0x8cff00,0x00ff42,0x00df9e,0x00ffff,
        0x009cff,0x143dff,0x5900ff,0xa300ff,0xff00ee,0xff007e,0xff997e,0xffffff
    };
    static readonly string[] names={"Red","Orange","Amber","Yellow","Lime","Green","Mint","Cyan",
        "Sky blue","Blue","Indigo","Purple","Magenta","Pink","Peach","White"};
    static readonly string[] groups={"Effect default","All 16 colours","Vivid","Pastel","Warm","Cool","Custom"};
    static readonly int[][] options={
        null,chips,
        new int[]{0xff002a,0xff8200,0xffef00,0x00ff38,0x00efff,0x152bff,0xa000ff,0xff0082},
        new int[]{0xff7391,0xffb77c,0xffef8d,0x79ffb2,0x78eaff,0xb79aff,0xff81e1},
        new int[]{0xf50047,0xff3e00,0xff9a00,0xffec12,0xff8f80,0xff1469},
        new int[]{0x18ff83,0x00faff,0x008aff,0x162aff,0x8e00ff,0xe904ff},null
    };
    const int Custom=6;
    readonly ComboBox group=new ComboBox();
    readonly ToolTip tips=new ToolTip();
    readonly Button[] swatches=new Button[16];
    readonly Label hint=new Label();
    int groupId, mask;
    int[] active=palette;
    int[] Colours {get{return active;}}
    static int[] Selected(int bits){
        var result=new System.Collections.Generic.List<int>();
        for(int i=0;i<chips.Length;i++)if((bits&(1<<i))!=0)result.Add(chips[i]);
        return result.ToArray();
    }
    void Pick(int i){
        if(groupId!=Custom)mask=1<<i;
        else if(mask!=(1<<i))mask^=1<<i;
        ApplyGroup(Custom,true);
    }
    void ApplyGroup(int id,bool save) {
        if(id<0 || id>=groups.Length)id=0;
        if(mask<1 || mask>65535)mask=65535;
        groupId=id;
        reached.Clear();
        active=id==0?themes[modeId]:(id==Custom?Selected(mask):options[id]);
        group.SelectedIndex=id;
        for(int i=0;i<chips.Length;i++){
            var b=swatches[i];
            bool on=id==Custom && (mask&(1<<i))!=0;
            b.Text=on?"✓":"";
            b.AccessibleName=names[i]+(on?" selected":"");
        }
        hint.Text=id==Custom?(active.Length==1?"One colour selected. Tap more to cycle.":active.Length+" colours selected. Tap to add or remove."):
            "Tap a colour to start a custom selection.";
        phase=0;
        if(save){source=current;target=source==active[0] && active.Length>1?1:0;}
        else {source=current=active[0];target=active.Length>1?1:0;}
        if(save)Save();
    }
    void AddPicker(){
        Caption(new Label(),"Colours",24,256,124,34,11,true);
        group.DropDownStyle=ComboBoxStyle.DropDownList;group.AccessibleName="Colour palette";
        group.Font=new Font("Segoe UI",11);group.Items.AddRange(groups);
        Place(group,158,260,250,34);
        group.SelectionChangeCommitted+=delegate{ApplyGroup(group.SelectedIndex,true);};
        Caption(hint,"",24,294,390,28,9.5f);
        for(int k=0;k<chips.Length;k++){
            int i=k;int rgb=chips[i];Button b=swatches[i]=new Button();
            b.UseVisualStyleBackColor=false;b.BackColor=Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);
            b.ForeColor=(b.BackColor.R*299+b.BackColor.G*587+b.BackColor.B*114)>145000?Color.Black:Color.White;
            b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=1;b.FlatAppearance.BorderColor=Color.FromArgb(212,216,224);
            b.Font=new Font("Segoe UI Symbol",12,FontStyle.Bold);b.Cursor=Cursors.Hand;
            Place(b,24+49*(i%8),326+38*(i/8),41,32);
            tips.SetToolTip(b,names[i]);b.Click+=delegate{Pick(i);};
        }
    }

    readonly NotifyIcon tray=new NotifyIcon();
    readonly ContextMenuStrip menu=new ContextMenuStrip();
    readonly System.Windows.Forms.Timer tick=new System.Windows.Forms.Timer();
    readonly Stopwatch clock=new Stopwatch();
    readonly Color ink=Color.FromArgb(23,32,48), violet=Color.FromArgb(88,59,198);
    int source=palette[0], current=palette[0], target=1;
    bool paused, dim, quitting;
    double phase;
    static int Read(string key,int fallback) {
        try {object value=Registry.GetValue(Settings,key,fallback);return value is int?(int)value:fallback;}
        catch{return fallback;}
    }
    static int Position(int ms) {
        int pos=Array.IndexOf(times,ms);
        return pos<0?Array.IndexOf(times,1000):pos;
    }
    void Save() {
        try {
            Registry.SetValue(Settings,"Milliseconds",times[slider.Value],RegistryValueKind.DWord);
            Registry.SetValue(Settings,"FadeThroughBlack",dim?1:0,RegistryValueKind.DWord);
            Registry.SetValue(Settings,"EffectId",modeId,RegistryValueKind.DWord);
            Registry.SetValue(Settings,"Palette"+modeId,groupId,RegistryValueKind.DWord);
            Registry.SetValue(Settings,"Chips"+modeId,mask,RegistryValueKind.DWord);
        } catch {note.Text="Speed changed for this session only.";}
    }
    void Place(Control c,int x,int y,int w,int h) {
        if(y>=220)y+=40;
        c.SetBounds(x,y,w,h);Controls.Add(c);
    }
    void Caption(Label l,string text,int x,int y,int w,int h,float size,bool bold=false) {
        l.Text=text;l.Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular);
        l.TextAlign=ContentAlignment.MiddleLeft; Place(l,x,y,w,h);
    }
    void MakeButton(Button b,string text,int x,int y,int w,bool highlight=false) {
        b.Text=text;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
        b.BackColor=highlight?violet:Color.FromArgb(233,231,247);
        b.ForeColor=highlight?Color.White:ink;b.Cursor=Cursors.Hand;
        b.Font=new Font("Segoe UI",10,FontStyle.Bold);Place(b,x,y,w,40);
    }
    readonly TrackBar brightness=new TrackBar();
    readonly Label percent=new Label();
    readonly ToolStripMenuItem levels=new ToolStripMenuItem("Brightness");
    readonly System.Windows.Forms.Timer levelTimer=new System.Windows.Forms.Timer();
    static int Limit(int value) {return Math.Max(0,Math.Min(100,value));}
    static uint LevelCommand(int value) {
        return 0xf4000000u | (uint)Math.Round(255.0*Limit(value)/100.0);
    }
    readonly Button lightButton=new Button();
    readonly ToolStripMenuItem lightItem=new ToolStripMenuItem();
    readonly ToolStripMenuItem pauseItem=new ToolStripMenuItem("Pause");
    bool lightOn=true;
    int remembered=100;
    void ShowPower(){
        lightButton.Text=lightItem.Text=lightOn?"Turn light off":"Turn light on";
        lightButton.BackColor=lightOn?violet:Color.FromArgb(0,120,86);
        if(live)primary.Enabled=lightOn;
        pauseItem.Enabled=lightOn;
        RefreshSample();
        UpdateSpeed();
    }
    void TogglePower(){
        ChooseLevel(lightOn?0:remembered);
    }
    // A separate envelope freezes the animation while the light changes state.
    // Reversing direction retains the exact point on the curve.
    const double FadeMs=800;
    readonly System.Windows.Forms.Timer envelope=new System.Windows.Forms.Timer();
    readonly Stopwatch fadeClock=new Stopwatch();
    double position=FadeMs;
    bool Rising {get{return lightOn && !asleep;}}
    double Gain {
        get{double x=position/FadeMs;return x*x*(3-2*x);}
    }
    int FadedColour {get{return Mix(0,current,Gain);}}
    void RefreshSample(){
        if(Visible && WindowState!=FormWindowState.Minimized){
            sample.BackColor=Led(current);sample.Invalidate();
        }
    }
    void BeginFade() {
        levelTimer.Stop();tick.Stop();clock.Stop();
        if(Rising && live)ApplyBrightness(false);
        fadeClock.Restart();
        if(position==(Rising?FadeMs:0)){StepFade(0);return;}
        envelope.Start();
        RefreshSample();
    }
    void StepFade(double elapsed){
        double delta=Math.Max(0,Math.Min(elapsed,60));
        position=Rising?Math.Min(FadeMs,position+delta):Math.Max(0,position-delta);
        if(live)Set(FadedColour);
        RefreshSample();
        if(position!=(Rising?FadeMs:0))return;
        envelope.Stop();fadeClock.Stop();
        if(!Rising && live && applied!=0){
            Execute(0x67,LevelCommand(0));applied=0;
        }
        if(Rising && !paused && (live || Visible)){
            clock.Restart();tick.Start();
        }
        if(live)ReportStartup();
    }
    void BuildFade(){
        envelope.Interval=20;
        envelope.Tick+=delegate{
            double dt=fadeClock.Elapsed.TotalMilliseconds;
            fadeClock.Restart();
            try{StepFade(dt);}
            catch(Exception err){
                envelope.Stop();MessageBox.Show(err.Message,"Keyboard light");End();
            }
        };
    }
    void SyncPower(){
        bool wasOn=lightOn;
        lightOn=brightness.Value>0;
        if(lightOn)remembered=brightness.Value;
        if(wasOn!=lightOn){
            asleep=false;
            if(!lightOn)idlePoll.Stop();
            else{
                runningFor.Restart();
                idlePoll.Enabled=live && idleSeconds>0;
            }
            ShowPower();
            try{BeginFade();}
            catch(Exception e){MessageBox.Show(e.Message,"Keyboard light");}
        }else if(live && !asleep && !levelTimer.Enabled)levelTimer.Start();
    }
    int applied=-1;
    void ApplyBrightness(bool force) {
        if(!live || asleep)return;
        int pct=brightness.Value;
        if(!force && applied==pct)return;
        Execute(0x67,LevelCommand(pct));
        applied=pct;
        // Also send black at zero for controllers with a minimum PWM level.
        last=-1;
        Set(pct==0?0:FadedColour);
    }
    void ShowLevel() {
        int pct=brightness.Value;
        percent.Text=pct+"%";
        levels.Text="Brightness ("+percent.Text+")";
        foreach(ToolStripMenuItem item in levels.DropDownItems)
            item.Checked=(int)item.Tag==pct;
        RefreshSample();
    }
    void ChooseLevel(int pct) {
        brightness.Value=Limit(pct);
    }
    void BuildBrightness() {
        Caption(new Label(),"Brightness",24,214,106,34,11,true);
        brightness.Minimum=0;brightness.Maximum=100;
        brightness.SmallChange=1;brightness.LargeChange=10;
        brightness.TickStyle=TickStyle.None;
        brightness.AccessibleName="Keyboard brightness in percent";
        brightness.Value=Limit(Read("Brightness",100));
        lightOn=brightness.Value>0;
        remembered=lightOn?brightness.Value:Math.Max(1,Limit(Read("LastLitBrightness",100)));
        position=lightOn?FadeMs:0;
        if(!lightOn)idlePoll.Stop();
        brightness.TabIndex=1;
        Place(brightness,122,219,239,34);
        Caption(percent,"",351,214,57,34,10,true);
        percent.TextAlign=ContentAlignment.MiddleRight;percent.ForeColor=violet;
        tips.SetToolTip(brightness,"Keyboard brightness from 0% (off) to 100%. Use arrow keys for 1% steps.");
        foreach(int value in new int[]{0,10,25,50,75,90,100}) {
            int preset=value;
            var item=new ToolStripMenuItem(preset==0?"0% (off)":preset+"%");
            item.Tag=preset;
            item.Click+=delegate{ChooseLevel(preset);};
            levels.DropDownItems.Add(item);
        }
        // Coalesce mouse events to avoid writing every pixel of a drag to the keyboard.
        levelTimer.Interval=40;
        levelTimer.Tick+=delegate{
            levelTimer.Stop();
            try{ApplyBrightness(false);}
            catch(Exception err){MessageBox.Show(err.Message,"Keyboard brightness");}
        };
        brightness.ValueChanged+=delegate{
            SyncPower();
            ShowLevel();
            try{
                Registry.SetValue(Settings,"LastLitBrightness",remembered,RegistryValueKind.DWord);
                Registry.SetValue(Settings,"Brightness",brightness.Value,RegistryValueKind.DWord);
            }
            catch{note.Text="Brightness changed for this session only.";}
        };
        ShowLevel();
    }
    void Adjust(int change) {slider.Value=Math.Max(0,Math.Min(times.Length-1,slider.Value+change));}
    void UpdateSpeed() {
        int ms=times[slider.Value];
        string text=(ms/1000.0).ToString("0.##")+" s per colour";
        tempo.Text=text;tray.Text=lightOn?"G6 Colours  |  "+text:"G6 Colours  |  Light off";
        slower.Enabled=slider.Value>0;faster.Enabled=slider.Value<times.Length-1;
    }
    // Windows supplies the time of the last input in this session, without key or pointer data.
    [StructLayout(LayoutKind.Sequential)]
    struct LastInput {public uint size,time;}
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput info);
    static readonly int[] idleChoices={0,10,15,30,60,120,300,600,900,1800,3600};
    static readonly string[] idleLabels={"Off","10 seconds","15 seconds","30 seconds","1 minute","2 minutes","5 minutes","10 minutes","15 minutes","30 minutes","1 hour"};
    readonly ComboBox sleepBox=new ComboBox();
    readonly ToolStripMenuItem sleepMenu=new ToolStripMenuItem("Sleep timer");
    readonly System.Windows.Forms.Timer idlePoll=new System.Windows.Forms.Timer();
    readonly Stopwatch runningFor=new Stopwatch();
    bool asleep;
    int idleSeconds;
    static uint IdleTime() {
        var value=new LastInput {size=(uint)Marshal.SizeOf(typeof(LastInput))};
        if(!GetLastInputInfo(ref value))return 0;
        uint dt=unchecked((uint)Environment.TickCount-value.time);
        return dt>Int32.MaxValue?0:dt;
    }
    void SetSleeping(bool sleep) {
        if(!lightOn || asleep==sleep)return;
        asleep=sleep;
        if(sleep)tray.Text="G6 Colours  |  Keyboard asleep";
        else UpdateSpeed();
        BeginFade();
    }
    void CheckIdle(uint idleMs){
        SetSleeping(idleSeconds>0 && idleMs>=idleSeconds*1000);
    }
    void ChooseTimeout(int seconds,bool persist){
        int n=Array.IndexOf(idleChoices,seconds);
        if(n<0)n=3;
        idleSeconds=idleChoices[n];sleepBox.SelectedIndex=n;
        for(int j=0;j<idleChoices.Length;j++)
            ((ToolStripMenuItem)sleepMenu.DropDownItems[j]).Checked=j==n;
        if(persist){
            try{Registry.SetValue(Settings,"IdleSeconds",idleSeconds,RegistryValueKind.DWord);}
            catch{note.Text="Timer changed for this session only.";}
        }
        if(live){
            idlePoll.Enabled=lightOn && idleSeconds!=0;
            if(asleep)SetSleeping(false);
        }
    }
    void BuildSleep(){
        Caption(new Label(),"Sleep timer",24,401,130,35,11,true);
        sleepBox.AccessibleName="Keyboard sleep after inactivity";
        sleepBox.DropDownStyle=ComboBoxStyle.DropDownList;
        sleepBox.Font=new Font("Segoe UI",11);sleepBox.Items.AddRange(idleLabels);
        Place(sleepBox,158,404,250,34);
        tips.SetToolTip(sleepBox,"Turn off the keyboard light after inactivity. Use the keyboard or mouse to wake it.");
        for(int j=0;j<idleChoices.Length;j++){
            int seconds=idleChoices[j];
            sleepMenu.DropDownItems.Add(idleLabels[j],null,delegate{ChooseTimeout(seconds,true);});
        }
        sleepBox.SelectionChangeCommitted+=delegate{ChooseTimeout(idleChoices[sleepBox.SelectedIndex],true);};
        runningFor.Start();
        idlePoll.Interval=150;
        idlePoll.Tick+=delegate{
            try{
                uint elapsed=(uint)Math.Min(runningFor.ElapsedMilliseconds,(long)Int32.MaxValue);
                CheckIdle(Math.Min(elapsed,IdleTime()));
            }catch(Exception err){
                idlePoll.Stop();tick.Stop();MessageBox.Show(err.Message,"G6 Colours");End();
            }
        };
        ChooseTimeout(Read("IdleSeconds",30),false);
    }
    void Pause() {
        if(!lightOn)return;
        paused=!paused;
        if(paused)tick.Stop();else if(!asleep && !envelope.Enabled){clock.Restart();tick.Start();}
        primary.Text=paused?"Resume":"Pause";
        pauseItem.Text=primary.Text;
    }
    void OpenPanel() {
        Show();WindowState=FormWindowState.Normal;Activate();slider.Focus();
    }
    void End() {quitting=true;Close();if(background)Application.ExitThread();}
    void UpdateNote(){
        note.Text=modeId==8?"The wave moves left in the preview. All keys follow the centre marker.":
            live?"Changes save automatically. Close to keep running in the tray.":"Preview only. Starting asks for Windows approval.";
    }
    void ChooseEffect(int id,bool save) {
        if(id<0 || id>=effects.Length)id=0;
        modeId=id;dim=id==1;phase=0;
        mask=Read("Chips"+modeId,65535);
        ApplyGroup(Read("Palette"+modeId,0),save);
        if(effect.SelectedIndex!=id)effect.SelectedIndex=id;
        if(save)UpdateNote();
        for(int n=0;n<presets.DropDownItems.Count;n++)
            ((ToolStripMenuItem)presets.DropDownItems[n]).Checked=n==id;
        if(save)Save();
    }
    Color Led(int rgb){
        int scaled=Mix(0,rgb,Gain*remembered/100.0);
        return Color.FromArgb(255,(scaled>>16)&255,(scaled>>8)&255,scaled&255);
    }
    // Positive time and positive horizontal offset move the band to the left.
    int Wave(double offset) {
        double pos=target-1+phase+offset;
        int i=(int)Math.Floor(pos);
        int j=(i%active.Length+active.Length)%active.Length;
        int a=(i==target-1)?source:active[j];
        return Mix(a,active[(j+1)%active.Length],pos-i);
    }
    void DrawWave(object sender,PaintEventArgs e) {
        if(position<=0 || modeId!=8 || active.Length<2)return;
        int w=sample.ClientSize.Width,h=sample.ClientSize.Height;
        double span=Math.Min(6,active.Length);
        using(var brush=new SolidBrush(Color.Black)){
            for(int x=0;x<w;x+=2){
                brush.Color=Led(Wave(span*(x-w/2)/w));
                e.Graphics.FillRectangle(brush,x,0,2,h);
            }
        }
        int m=w/2;
        e.Graphics.FillPolygon(Brushes.Black,new Point[]{new Point(m-9,0),new Point(m+9,0),new Point(m,10)});
        e.Graphics.FillPolygon(Brushes.White,new Point[]{new Point(m-7,0),new Point(m+7,0),new Point(m,8)});
        e.Graphics.FillRectangle(Brushes.Black,m-2,h-9,5,9);
        e.Graphics.FillRectangle(Brushes.White,m-1,h-8,3,8);
    }
    void Render(double elapsed) {
        if(!lightOn || asleep || envelope.Enabled || paused)return;
        phase=Math.Min(1,phase+Math.Min(elapsed,80)/times[slider.Value]);
        current=modeId==8?Wave(0):modeId==2?Mix(source,Colours[target],phase):Frame(source,Colours[target],phase,dim);
        if(modeId==6) {
            double glow=0.025+0.975*(1+Math.Cos(2*Math.PI*phase))/2;
            current=Mix(0,current,glow);
        }
        if(live) {if(applied>0)Set(current); ReportStartup();}
        if(Visible && WindowState!=FormWindowState.Minimized)
            {sample.BackColor=Led(current);if(modeId==8)sample.Invalidate();}
        if(phase>=1) {
            if(live && applied>0 && background && !verified){
                reached.Add(current);
                if(reached.Count>=Math.Min(6,active.Length)) {
                    verified=true;
                    try{Registry.SetValue(Settings,"StartupColours",Process.GetCurrentProcess().Id+"|"+effects[modeId]+"|"+reached.Count+"|"+sent);}catch{}
                }
            }
            source=current;phase=0;
            target=(target+(modeId==7?random.Next(1,Colours.Length):1))%Colours.Length;
        }
    }
    G6(bool hardware) {
        live=hardware;
        AutoScaleDimensions=new SizeF(96,96); AutoScaleMode=AutoScaleMode.Dpi;
        Text=live?"G6 Colours  |  Keyboard":"G6 Colours  |  Preview";
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath)??SystemIcons.Application;
        StartPosition=FormStartPosition.CenterScreen; FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false;ClientSize=new Size(432,580);BackColor=Color.FromArgb(248,249,253);ForeColor=ink;
        Font=new Font("Segoe UI",10);
        Caption(new Label(),"Colour speed",22,13,198,39,17,true);
        Caption(tempo,"",214,14,196,39,12,true);tempo.TextAlign=ContentAlignment.MiddleRight;tempo.ForeColor=violet;
        Place(sample,24,64,384,44);sample.BackColor=Color.Teal;sample.AccessibleName="Live colour preview";sample.Paint+=DrawWave;
        slider.Minimum=0;slider.Maximum=times.Length-1;slider.Value=Position(Read("Milliseconds",1000));
        slider.TickStyle=TickStyle.None;slider.LargeChange=3;slider.AccessibleName="Colour speed";
        Place(slider,14,124,404,40);slider.TabIndex=0;
        MakeButton(slower,"−  Slower",24,166,128);
        var reset=new Button();MakeButton(reset,"Reset",160,166,112);
        MakeButton(faster,"Faster  +",280,166,128);
        slider.ValueChanged+=delegate{UpdateSpeed();Save();};
        slower.Click+=delegate{Adjust(-1);};faster.Click+=delegate{Adjust(1);};
        reset.Click+=delegate{slider.Value=Position(1000);};
        Caption(new Label(),"Effect",24,220,100,40,11,true);
        effect.DropDownStyle=ComboBoxStyle.DropDownList;effect.AccessibleName="Lighting effect";
        effect.Font=new Font("Segoe UI",11);effect.Items.AddRange(effects);
        Place(effect,158,225,250,36);
        for(int i=0;i<effects.Length;i++){
            int id=i;
            presets.DropDownItems.Add(effects[id],null,delegate{ChooseEffect(id,true);});
        }
        AddPicker();BuildSleep();BuildBrightness();BuildFade();
        ChooseEffect(Read("EffectId",Read("FadeThroughBlack",0)==1?1:0),false);
        effect.SelectionChangeCommitted+=delegate{ChooseEffect(effect.SelectedIndex,true);};
        Caption(note,live?"Changes apply immediately. Close to keep running in the tray.":
            "Preview only. Starting will ask for Windows approval to control the keyboard.",24,440,384,44,9.5f);
        note.ForeColor=Color.FromArgb(67,78,99);UpdateNote();
        MakeButton(lightButton,"Turn light off",24,485,158,true);
        lightButton.Click+=delegate{TogglePower();};
        lightItem.Click+=delegate{TogglePower();};
        MakeButton(primary,live?"Pause":"Start keyboard lighting",192,485,live?112:216,!live);
        if(live) {
            position=0;
            Set(0);
            ApplyBrightness(true);
            if(lightOn)BeginFade();else ReportStartup();
            primary.Click+=delegate{Pause();};
            var exit=new Button();MakeButton(exit,"Exit",314,485,94);exit.Click+=delegate{End();};
            menu.Items.Add(lightItem);
            menu.Items.Add("Lighting controls",null,delegate{OpenPanel();});
            menu.Items.Add("Faster",null,delegate{Adjust(1);});
            menu.Items.Add("Slower",null,delegate{Adjust(-1);});
            pauseItem.Click+=delegate{Pause();};menu.Items.Add(pauseItem);
            menu.Items.Add(levels);menu.Items.Add(presets);menu.Items.Add(sleepMenu);
            menu.Items.Add("Exit",null,delegate{End();});
            tray.Icon=Icon;tray.ContextMenuStrip=menu;tray.Visible=true;
            tray.MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)OpenPanel();};
            FormClosing+=delegate(object sender,FormClosingEventArgs e){
                if(!quitting && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}
            };
        } else primary.Click+=delegate{StartLive();};
        ShowPower();
        tick.Interval=25;
        tick.Tick+=delegate{
            double elapsed=clock.Elapsed.TotalMilliseconds;clock.Restart();
            try{Render(elapsed);}catch(Exception err){tick.Stop();MessageBox.Show(err.Message,"G6 Colours");End();}
        };
        Shown+=delegate{slider.Focus();if(!live && lightOn && !envelope.Enabled){clock.Start();tick.Start();}};
        FormClosed+=delegate{envelope.Stop();idlePoll.Stop();tick.Stop();tray.Visible=false;if(background)Application.ExitThread();};
    }
    protected override void Dispose(bool disposing) {
        if(disposing){envelope.Dispose();levelTimer.Dispose();idlePoll.Dispose();tips.Dispose();tick.Dispose();tray.Dispose();menu.Dispose();}
        base.Dispose(disposing);
    }
    void StartLive() {
        try{
            Save();
            var psi=new ProcessStartInfo(Application.ExecutablePath,"--live"){UseShellExecute=true,Verb="runas"};
            using(Process p=Process.Start(psi)){if(p!=null)End();}
        }catch(System.ComponentModel.Win32Exception e){note.Text=e.NativeErrorCode==1223?"Preview only. Windows approval was cancelled.":e.Message;}
    }
    [STAThread] static int Main(string[] args) {
        string mode=args.Length==0?"":args[0];
        Application.EnableVisualStyles();
        if(mode=="--selftest") {
            int test=SelfTest();if(test!=0)return test;
            string temp="Software\\G6SpeedTest"+Guid.NewGuid().ToString("N");
            Settings="HKEY_CURRENT_USER\\"+temp;
            try{
            using(var form=new G6(false)) {
                if(form.brightness.Value!=100 || LevelCommand(0)!=0xf4000000u ||
                    LevelCommand(50)!=0xf4000080u || LevelCommand(100)!=0xf40000ffu)return 41;
                for(int pct=0;pct<=100;pct++){
                    form.ChooseLevel(pct);
                    while(form.envelope.Enabled)form.StepFade(25);
                    if(form.percent.Text!=pct+"%" || form.Led(0xffffff).R!=(int)(LevelCommand(pct)&255))return 42;
                    if(pct>0 && LevelCommand(pct)<=LevelCommand(pct-1))return 43;
                }
                form.ChooseLevel(37);
                int held=form.current;
                form.TogglePower();
                for(int n=1;n<=32;n++){
                    double before=form.Gain;
                    form.StepFade(25);
                    if(form.Gain>=before || form.current!=held)return 61;
                }
                if(form.Gain!=0 || form.FadedColour!=0 || form.envelope.Enabled)return 62;
                form.TogglePower();
                for(int n=1;n<=32;n++){
                    double before=form.Gain;
                    form.StepFade(25);
                    if(form.Gain<=before || form.current!=held)return 63;
                    if(n==16 && form.Gain!=0.5)return 64;
                }
                if(form.Gain!=1 || form.FadedColour!=held || form.brightness.Value!=37)return 65;
                form.TogglePower();
                for(int n=0;n<10;n++)form.StepFade(25);
                double partial=form.Gain;
                form.TogglePower();
                if(form.Gain!=partial)return 66;
                for(int n=0;n<10;n++)form.StepFade(25);
                if(form.Gain!=1 || form.envelope.Enabled)return 67;
                form.SetSleeping(true);
                for(int n=0;n<32;n++)form.StepFade(25);
                if(form.Gain!=0 || !form.lightOn || form.brightness.Value!=37)return 68;
                form.SetSleeping(false);
                for(int n=0;n<32;n++)form.StepFade(25);
                if(form.Gain!=1 || form.FadedColour!=held)return 69;
                if(form.brightness.Value!=37 || form.asleep)return 44;
                using(var loaded=new G6(false))if(loaded.brightness.Value!=37)return 45;
                int original=form.current;
                form.TogglePower();
                form.CheckIdle(90000);form.CheckIdle(0);form.Render(25);
                if(form.lightOn || form.asleep || form.current!=original || form.brightness.Value!=0 || form.lightItem.Text!="Turn light on")return 51;
                using(var check=new G6(false)){
                    if(check.lightOn || check.remembered!=37 || check.tick.Enabled)return 52;
                    check.lightItem.PerformClick();
                    if(!check.lightOn || check.brightness.Value!=37 || check.lightButton.Text!="Turn light off")return 53;
                }
                form.TogglePower();if(!form.lightOn || form.brightness.Value!=37)return 54;
                form.SetSleeping(true);form.TogglePower();form.CheckIdle(0);
                if(form.asleep || form.lightOn || form.tick.Enabled)return 55;
                form.TogglePower();
                form.paused=true;form.TogglePower();form.TogglePower();
                if(!form.paused || form.tick.Enabled)return 56;
                form.paused=false;
                form.ChooseLevel(100);
                if(form.idleSeconds!=30)return 31;
                IdleTime();
                foreach(int seconds in idleChoices){
                    form.ChooseTimeout(seconds,true);
                    int frozen=form.current;
                    double savedPhase=form.phase;
                    if(seconds==0){
                        form.CheckIdle(86400000);
                        if(form.asleep)return 32;
                    }else{
                        form.CheckIdle((uint)(seconds*1000-1));if(form.asleep)return 33;
                        form.CheckIdle((uint)(seconds*1000));if(!form.asleep)return 34;
                        form.CheckIdle(0);if(form.asleep || form.phase!=savedPhase || form.current!=frozen)return 35;
                    }
                    using(var trial=new G6(false))if(trial.idleSeconds!=seconds)return 36;
                }
                form.ChooseTimeout(30,true);
                form.paused=true;form.CheckIdle(30000);form.CheckIdle(0);
                if(form.tick.Enabled || !form.paused)return 37;
                form.paused=false;
                for(int i=0;i<times.Length;i++){
                    if(Position(times[i])!=i || (i>0 && times[i]>=times[i-1]))return 10;
                }
                if(times[form.slider.Value]!=1000)return 12;
                for(int i=0;i<35;i++)form.Adjust(1);
                if(times[form.slider.Value]!=250 || form.faster.Enabled)return 13;
                for(int i=0;i<10;i++)form.Render(25);
                if(form.current!=palette[1])return 14;
                for(int i=0;i<35;i++)form.Adjust(-1);
                if(times[form.slider.Value]!=30000 || form.slower.Enabled)return 15;
                form.slider.Value=Position(500);
                for(int id=0;id<effects.Length;id++){
                    form.ChooseEffect(id,true);
                    for(int frame=0;frame<320;frame++){
                        form.Render(25);
                        if(form.current<0 || form.current>0xffffff || form.target>=form.Colours.Length)return 17;
                    }
                    using(var check=new G6(false))if(check.modeId!=id || times[check.slider.Value]!=500)return 18;
                }
                for(int id=0;id<effects.Length;id++){
                    form.ChooseEffect(id,true);
                    if(id==8){
                        form.Render(25);double shift=25.0/times[form.slider.Value];
                        int onRight=form.Wave(shift);
                        form.Render(25);
                        if(form.current!=onRight)return 25;
                    }
                    var seen=new System.Collections.Generic.HashSet<int>();
                    for(int n=0;n<100;n++){
                        for(int t=0;t<20;t++)form.Render(25);
                        seen.Add(form.current);
                    }
                    if(seen.Count<6)return 19;
                    for(int g=0;g<groups.Length;g++){
                        form.ApplyGroup(g,true);
                        if(form.Colours.Length<5)return 20;
                        for(int n=0;n<100;n++)form.Render(25);
                    }
                    form.ApplyGroup(0,true);form.Pick(0);
                    for(int n=0;n<50;n++)form.Render(25);
                    if(form.Colours.Length!=1)return 21;
                    form.Pick(5);form.Pick(9);form.Pick(15);
                    if(form.Colours.Length!=4)return 22;
                    using(var check=new G6(false))if(check.modeId!=id || check.Colours.Length!=4 || check.Colours[3]!=0xffffff)return 23;
                    form.Pick(0);if(form.Colours.Length!=3)return 24;
                }
                form.ChooseEffect(1,true);
                for(int i=0;i<45;i++)form.Render(25);
                if(form.current<0 || form.current>0xffffff || sent!=0)return 11;
            }
            using(var reopened=new G6(false)){
                if(times[reopened.slider.Value]!=500 || !reopened.dim)return 16;
            }
            }finally{Registry.CurrentUser.DeleteSubKey(temp,false);}
            return 0;
        }
        if(mode==""){
            try {
                using(var existing=Mutex.OpenExisting(LockName,System.Security.AccessControl.MutexRights.Synchronize)) {
                    MessageBox.Show("G6 Colours is running. Click the rainbow ring in the system tray to adjust your speed or effect.","G6 Colours");
                    return 0;
                }
            } catch(WaitHandleCannotBeOpenedException){} catch(UnauthorizedAccessException){}
            using(var panel=new G6(false))Application.Run(panel);return 0;
        }
        background=mode=="--background";
        if(!background && mode!="--live")return 2;
        if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))return 5;
        try {

            bool first;
            using(var mutex=new Mutex(true,LockName,out first)){
                if(!first){if(background)return 0;MessageBox.Show("Click the rainbow ring in your system tray to change speed.","G6 Colours");return 183;}
                // The ACPI device can still be starting shortly after sign-in.
                for(int i=0;;i++){
                    try { Check(); Execute(0x67,0xe007f001u);break; }
                    catch(System.ComponentModel.Win32Exception){
                        if(handle!=IntPtr.Zero){WmiCloseBlock(handle);handle=IntPtr.Zero;}
                        if(!background || i>=4)throw;
                        Thread.Sleep(2000);
                    }
                }
                using(var panel=new G6(true)){
                    if(background){
                        IntPtr ready=panel.Handle;
                        // The fade timer starts the animation when it reaches full output.
                        Application.Run();
                    } else Application.Run(panel);
                }
            }
            return 0;
        }catch(Exception e){if(!background)MessageBox.Show(e.Message,"G6 Colours");return 1;}
        finally{if(handle!=IntPtr.Zero)WmiCloseBlock(handle);}
    }
}
