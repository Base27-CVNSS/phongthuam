using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Security.Cryptography;
using NAudio.Wave;
#if NETFRAMEWORK
using System.Web.Script.Serialization;
#else
using System.Text.Json;
#endif

internal sealed partial class Studio : Form
{
    const string Title="Phòng thu âm Việt - Long Ngo (bản thử nghiệm)";
    const string Version="1.4";
    const string Pledge="Tôi là chủ giọng hoặc đã được phép nhân bản và sử dụng giọng này. Tôi có quyền sử dụng bản ghi.";
    static readonly string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PhongThuAmViet");
    static readonly string Terms=Path.Combine(AppContext.BaseDirectory,"Terms.txt");
    static readonly Color Ink=Color.FromArgb(23,43,55), Teal=Color.FromArgb(12,117,106), Pale=Color.FromArgb(225,245,240), Muted=Color.FromArgb(81,102,109), Mist=Color.FromArgb(239,245,244), White=Color.White;
    static Font Face(float pt=10,bool bold=false)=>new Font("Segoe UI",pt,bold?FontStyle.Bold:FontStyle.Regular);
    readonly TextBox script=new TextBox { Dock=DockStyle.Fill,Multiline=true,MaxLength=500000,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,Font=Face(14),ForeColor=Ink,AcceptsReturn=true,Margin=new Padding(13,16,9,8),AccessibleName="Kịch bản"};
    readonly NumericUpDown gap=new NumericUpDown{Minimum=0,Maximum=3000,Increment=50,Value=350,Width=74};
    readonly TrackBar speed=new TrackBar{Minimum=80,Maximum=125,Value=100,TickStyle=TickStyle.None,Dock=DockStyle.Fill,AutoSize=false,AccessibleName="Tốc độ đọc"};
    readonly Label title=LabelOf("Đọc văn bản",17,true), stats=LabelOf("",9,false), status=LabelOf("Đang nạp giọng…",9), pace=LabelOf("",10,true);
    readonly ListBox voices=new ListBox{Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=62,IntegralHeight=false,AccessibleName="Danh sách giọng đọc"};
    readonly List<string[]> library=new List<string[]>();
    readonly string[] ids={"","","",""};
    readonly Button[] roleButtons=new Button[4], tabs=new Button[4];
    readonly List<Button> navigation=new List<Button>();
    readonly FlowLayoutPanel roles=Row(), toolbar=Row(), cues=Row(), templates=Row();
    readonly TableLayoutPanel workspace=Grid(1,1), main=Grid(1,1);
    readonly Button stop=Btn("Dừng",76), listen=Btn("▶  Nghe lại",110);
    readonly TrackBar volume=new TrackBar{Minimum=0,Maximum=100,Value=85,TickStyle=TickStyle.None,Width=90,Height=30,AutoSize=false,AccessibleName="Âm lượng"};
    readonly WaveStrip strip=new WaveStrip();
    readonly Timer playTimer=new Timer{Interval=100};
    readonly string temp=Path.Combine(Path.GetTempPath(),"PTV-"+Guid.NewGuid().ToString("N"));
    WaveOutEvent? player;
    WaveFileReader? reader;
    Process? active;
    int role;
    bool working,checking;
    string? last;
    string dictionary="";
    readonly List<string> history=new List<string>();
    static Label LabelOf(string s,float size=10,bool bold=false)=>new Label{Text=s,Font=Face(size,bold),Dock=DockStyle.Fill,ForeColor=bold?Ink:Muted,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,Margin=new Padding(4,0,4,0)};
    static FlowLayoutPanel Row()=>new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Margin=Padding.Empty};
    static TableLayoutPanel Grid(int cols,int rows)=>new TableLayoutPanel{ColumnCount=cols,RowCount=rows,Dock=DockStyle.Fill,Margin=Padding.Empty};
    static void Rows(TableLayoutPanel grid, params int[] heights) {
        grid.RowCount=heights.Length;
        foreach(int h in heights)grid.RowStyles.Add(h==0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,h));
    }
    static void Cols(TableLayoutPanel grid, params int[] widths) {
        grid.ColumnCount=widths.Length;
        foreach(int w in widths)grid.ColumnStyles.Add(w==0?new ColumnStyle(SizeType.Percent,100):new ColumnStyle(SizeType.Absolute,w));
    }
    static Button Btn(string caption,int w=100,bool primary=false) {
        var b=new Button{Text=caption,Width=w,Height=34,Cursor=Cursors.Hand,Font=Face(9.6f,true),FlatStyle=FlatStyle.Flat,Margin=new Padding(2,3,2,3),UseVisualStyleBackColor=false};
        b.FlatAppearance.BorderSize=0;
        Tint(b,primary);
        return b;
    }
    static void Tint(Button b,bool selected){
        b.BackColor=selected?Teal:Mist;
        b.ForeColor=selected?White:Ink;
        b.FlatAppearance.MouseOverBackColor=selected?Color.FromArgb(7,96,88):Pale;
    }
    static Button ActionBtn(string caption,int width,Action action,bool primary=false){
        var b=Btn(caption,width,primary);
        b.Click+=(_,_)=>action();
        return b;
    }
    Button WorkBtn(string caption,int width,Func<Task> action,bool primary=false)=>ActionBtn(caption,width,async()=>await Busy(action),primary);
    static Label Inline(string text,int width)=>new Label{Text=text,Width=width,Height=35,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Muted,Margin=new Padding(3,2,0,0)};
    [STAThread]
    static void Main(string[] args) {
#if NETFRAMEWORK
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
#else
        ApplicationConfiguration.Initialize();
#endif
        try {
            Directory.CreateDirectory(Home);
            using var studio=new Studio();
            studio.checking=args.Length==1 && args[0]=="--check-voices";
            if(!studio.checking && !studio.AcceptTerms())return;
            Application.Run(studio);
        }catch(Exception e){MessageBox.Show(e.Message,Title);Environment.ExitCode=1;}
    }
    public Studio(){
        Text=Title;
        Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Font=Face(); ForeColor=Ink;BackColor=Mist;
        AutoScaleMode=AutoScaleMode.Dpi;
        AutoScaleDimensions=new SizeF(96,96);
        StartPosition=FormStartPosition.CenterScreen;
        MinimumSize=new Size(1050,664);ClientSize=new Size(1280,768);
        Directory.CreateDirectory(temp);
        var dict=Path.Combine(Home,"dictionary.txt");
        if(File.Exists(dict))dictionary=File.ReadAllText(dict);
        Cols(main,0);Rows(main,64,0,74);Controls.Add(main);
        var header=Grid(5,1);Cols(header,52,0,310,112,130);header.BackColor=White;header.Padding=new Padding(18,8,16,8);
        header.Controls.Add(new PictureBox{Image=Icon?.ToBitmap(),SizeMode=PictureBoxSizeMode.CenterImage,Dock=DockStyle.Fill},0,0);
        header.Controls.Add(LabelOf("Phòng thu âm Việt",15,true),1,0);
        var chip=LabelOf("●    VieNeu Turbo INT8    ·    CPU    ·    48 kHz",10,true);
        chip.ForeColor=Teal;chip.BackColor=Pale;chip.TextAlign=ContentAlignment.MiddleCenter;chip.Margin=new Padding(0,6,14,6);
        header.Controls.Add(chip,2,0);
        header.Controls.Add(LabelOf("Tiếng Việt",10,true),3,0);
        header.Controls.Add(ActionBtn("Điều khoản",120,()=>ShowTerms(false)),4,0);
        main.Controls.Add(header,0,0);
        Cols(workspace,197,0,324);Rows(workspace,0);main.Controls.Add(workspace,0,1);
        var nav=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(11,16,6,12),BackColor=White,Margin=new Padding(0,1,0,1)};
        void Section(string s){
            var l=Inline(s,156);l.ForeColor=Teal;l.Font=Face(9,true);l.Margin=new Padding(10,7,0,0);nav.Controls.Add(l);
        }
        void Nav(string glyph,string s,Action a){
            var b=ActionBtn("  "+glyph+"    "+s,162,a);b.TextAlign=ContentAlignment.MiddleLeft;b.Height=38;
            b.BackColor=White;navigation.Add(b);nav.Controls.Add(b);
        }
        Section("TẠO BẢN THU");
        Nav("≡","Đọc văn bản",()=>Mode(0));
        Nav("☷","Hội thoại",()=>Mode(1));
        Nav("▤","Mở PDF / TXT",async()=>await Busy(OpenText));
        Nav("▦","Tạo hàng loạt",async()=>await Busy(Batch));
        Nav("+","Nhân bản giọng",CloneDialog);
        Section("THƯ VIỆN");
        Nav("Aa","Từ điển",EditDictionary);
        Nav("◷","Bản đã tạo",ShowHistory);
        Section("HỆ THỐNG");
        Nav("⚙","Cài đặt",Settings);
        Nav("ⓘ","Thông tin",About);
        nav.Controls.Add(Inline("  Long Ngo   ·   v0.3.0",160));
        workspace.Controls.Add(nav,0,0);

        var editor=Grid(1,6);Cols(editor,0);Rows(editor,52,44,44,0,46,32);
        editor.Padding=new Padding(14,8,14,9);editor.Margin=new Padding(16);editor.BackColor=White;
        var heading=Grid(2,1);Cols(heading,0,205);stats.TextAlign=ContentAlignment.MiddleRight;
        heading.Controls.Add(title,0,0);heading.Controls.Add(stats,1,0);
        editor.Controls.Add(heading,0,0);
        toolbar.Controls.AddRange(new Control[]{
            ActionBtn("Làm sạch",88,()=>script.Text=Regex.Replace(script.Text.Trim(),@"[ \t]+"," ")),
            ActionBtn("Dán",57,()=>script.Paste()),ActionBtn("Chép",62,()=>{if(script.TextLength>0)Clipboard.SetText(script.SelectionLength>0?script.SelectedText:script.Text);}),
            ActionBtn("Xóa",54,()=>{if(ReplaceOk())script.Clear();}),
            WorkBtn("Lưu TXT",82,SaveText)});
        editor.Controls.Add(toolbar,0,1);
        editor.Controls.Add(cues,0,2);
        editor.Controls.Add(script,0,3);
        templates.Controls.Add(Inline("Mẫu",45));
        templates.Controls.Add(ActionBtn("Giới thiệu",95,()=>Insert("Xin chào! Chào mừng bạn đến với Phòng thu âm Việt.")));
        templates.Controls.Add(ActionBtn("Kể chuyện",99,()=>Insert("Nắng vừa lên trên bến sông. Một chiếc xuồng lặng lẽ rẽ qua hàng dừa nước.")));
        templates.Controls.Add(ActionBtn("Hội thoại",91,()=>{Mode(1);Insert("@1 Hôm nay mình đi đâu?\r\n@2 Về Bến Tre nhé!");}));
        editor.Controls.Add(templates,0,4);
        var hint=LabelOf("Mỗi dòng là một lượt đọc. Dùng @1 đến @4 ở đầu dòng để đổi vai.",9);
        editor.Controls.Add(hint,0,5);
        workspace.Controls.Add(editor,1,0);
        script.TextChanged+=(_,_)=>Stats();
        var right=Grid(1,8);Cols(right,0);Rows(right,42,42,42,0,42,30,35,52);
        right.Margin=new Padding(0,1,0,1);right.Padding=new Padding(13,9,13,12);right.BackColor=White;
        var head=Grid(2,1);Cols(head,0,122);head.Controls.Add(LabelOf("GIỌNG ĐỌC",10,true),0,0);head.Controls.Add(ActionBtn("+  Nhân bản",115,CloneDialog),1,0);
        right.Controls.Add(head,0,0);
        for(int i=0;i<4;i++){
            int k=i;
            roleButtons[i]=ActionBtn("@"+(i+1),68,()=>SelectRole(k));roles.Controls.Add(roleButtons[i]);
            tabs[i]=ActionBtn(new[]{"Tất cả","Nam","Nữ","Của tôi"}[i],68,()=>Filter(k));tabs.Controls.Add(tabs[i]);
        }
        right.Controls.Add(roles,0,1);right.Controls.Add(tabs,0,2);
        voices.DrawItem+=DrawVoice;
        voices.SelectedIndexChanged+=(_,_)=>{
            if(voices.SelectedItem is string[] v){ids[role]=v[1];voices.Invalidate();Ready();}
        };
        voices.DoubleClick+=async(_,_)=>await Busy(Preview);
        right.Controls.Add(voices,0,3);
        var sample=Row();
        sample.Controls.Add(WorkBtn("▶  Nghe thử",122,Preview));
        sample.Controls.Add(WorkBtn("Xóa giọng riêng",152,DeleteVoice));
        right.Controls.Add(sample,0,4);
        right.Controls.Add(pace,0,5);right.Controls.Add(speed,0,6);
        speed.ValueChanged+=(_,_)=>Stats();
        var render=WorkBtn("Tạo giọng đọc   ·   WAV + SRT",275,Export,true);render.Dock=DockStyle.Fill;
        right.Controls.Add(render,0,7);workspace.Controls.Add(right,2,0);
        var bottom=Grid(6,1);Cols(bottom,125,0,170,100,205,86);bottom.Padding=new Padding(18,15,14,10);bottom.BackColor=White;
        bottom.Controls.Add(listen,0,0);bottom.Controls.Add(status,1,0);bottom.Controls.Add(strip,2,0);
        bottom.Controls.Add(volume,3,0);var delay=Row();delay.Controls.Add(Inline("Nghỉ (ms)",89));delay.Controls.Add(gap);
        bottom.Controls.Add(delay,4,0);bottom.Controls.Add(stop,5,0);main.Controls.Add(bottom,0,2);
        stop.Click+=(_,_)=>Stop();
        listen.Click+=(_,_)=>{if(last!=null)Play(last);};
        listen.Enabled=stop.Enabled=false;
        volume.ValueChanged+=(_,_)=>{if(player!=null)player.Volume=volume.Value/100f;};
        playTimer.Tick+=(_,_)=>{
            if(reader==null || player==null)return;
            strip.Progress=reader.Position/(double)Math.Max(1,reader.Length);strip.Invalidate();
            if(player.PlaybackState==PlaybackState.Stopped)EndPlayback();
        };
        Mode(0);Stats();
        Shown+=async(_,_)=>{
            if(checking){await Smoke();return;}
            await Busy(async()=>{await RefreshLibrary();Ready();});
        };
        FormClosing+=(_,_)=>Stop();
        FormClosed+=(_,_)=>{playTimer.Dispose();try{Directory.Delete(temp,true);}catch(IOException){}};
    }

    void Mode(int index){
        title.Text=index==1?"Hội thoại":"Đọc văn bản";
        for(int i=0;i<navigation.Count;i++){
            Tint(navigation[i],i==index);
            if(i!=index)navigation[i].BackColor=White;
        }
        if(index==0)SelectRole(0);
        else SelectRole(role);
        while(cues.Controls.Count>0)cues.Controls[0].Dispose();
        if(index==1){
            for(int i=0;i<4;i++){
                int n=i;
                cues.Controls.Add(ActionBtn("Vai @"+(n+1),85,()=>{
                    SelectRole(n);script.SelectionStart=script.GetFirstCharIndexOfCurrentLine();
                    string text=script.Text.Substring(script.SelectionStart);
                    script.SelectionLength=Regex.Match(text,@"^@[1-4] +").Length;Insert("@"+(n+1)+" ");
                }));
            }
        } else {
            foreach(var s in new[]{"Cười","Hắng giọng","Thở dài"})cues.Controls.Add(ActionBtn(s,s=="Hắng giọng"?109:77,()=>Insert("["+s.ToLowerInvariant()+"] ")));
            cues.Controls.Add(ActionBtn("Ngắt dòng",104,()=>Insert(Environment.NewLine)));
        }
        script.Focus();
    }
    void Stats(){
        int words=Regex.Matches(script.Text,@"\S+").Count;
        stats.Text=$"{script.TextLength:N0} ký tự   ·   {words:N0} từ";
        pace.Text=$"Tốc độ đọc    {speed.Value/100.0:0.00}×";
    }
    void Insert(string s){script.SelectedText=s;script.Focus();}
    bool ReplaceOk()=>script.TextLength==0 || MessageBox.Show(this,"Thay nội dung đang soạn?",Title,MessageBoxButtons.YesNo)==DialogResult.Yes;
    void Ready(){
        var v=library.FirstOrDefault(x=>x[1]==ids[role]);
        status.Text=v==null?"Chọn giọng đọc":$"Vai @{role+1}   ·   {Short(v)}";
    }
    static string Short(string[] v)=>v[0].Split('—')[0].Trim(' ','⭐');
    void SelectRole(int k){
        role=k;
        for(int i=0;i<4;i++)Tint(roleButtons[i],i==role);
        Filter(0);Ready();
    }
    void Filter(int k){
        for(int i=0;i<4;i++)Tint(tabs[i],i==k);
        voices.BeginUpdate();voices.Items.Clear();
        foreach(var v in library){
            if(k==3 && v[2]=="")continue;
            if((k==1||k==2) && (v[2]!="" || !Regex.IsMatch(v[0],k==1?@"—\s*Nam\b":@"—\s*Nữ\b",RegexOptions.IgnoreCase)))continue;
            voices.Items.Add(v);
            if(v[1]==ids[role])voices.SelectedItem=v;
        }
        voices.EndUpdate();
        if(voices.Items.Count==0)status.Text="Chưa có giọng trong nhóm này.";
        else Ready();
    }
    void DrawVoice(object? sender,DrawItemEventArgs e){
        if(e.Index<0)return;
        var v=(string[])voices.Items[e.Index];var r=e.Bounds;
        bool on=v[1]==ids[role];var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        using var bg=new SolidBrush(on?Pale:White);
        g.FillRectangle(bg,r);
        string label=Short(v);
        string sub=v[2]!=""?v[2]:v[0].Split('—').Last().Trim();
        using var circle=new SolidBrush(on?Teal:new[]{Color.FromArgb(227,240,251),Color.FromArgb(248,232,211),Pale,Color.FromArgb(241,231,249)}[e.Index%4]);
        int y=r.Y+(r.Height-36)/2;
        g.FillEllipse(circle,6,y,36,36);
        using var bold=Face(10,true);using var small=Face(9);
        var center=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix;
        var left=TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
        var initials=string.Concat(label.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).Take(2).Select(s=>s[0])).ToUpperInvariant();
        TextRenderer.DrawText(g,initials,small,new Rectangle(6,y,36,36),on?White:Ink,center);
        TextRenderer.DrawText(g,label,bold,new Rectangle(50,y-4,r.Width-78,22),Ink,left);
        TextRenderer.DrawText(g,sub,small,new Rectangle(50,y+18,r.Width-54,23),Muted,left);
        if(on)TextRenderer.DrawText(g,"✓",bold,new Rectangle(r.Width-27,y,26,26),Teal,center);
    }
    async Task RefreshLibrary(){
        var data=await Call<string[][]>(new{op="voices"});
        if(data.Length==0)throw new Exception("Không tìm thấy giọng đọc.");
        library.Clear();library.AddRange(data);
        for(int i=0;i<4;i++)if(!library.Any(v=>v[1]==ids[i]))ids[i]=data[i%data.Length][1];
        SelectRole(role);
    }
    async Task OpenText(){
        using var d=new OpenFileDialog{Filter="Văn bản và PDF|*.txt;*.pdf"};
        if(d.ShowDialog()!=DialogResult.OK||!ReplaceOk())return;
        script.Text=(await Call<string>(new{op="open",path=d.FileName})).Replace("\r\n","\n").Replace("\n","\r\n");
        Mode(Regex.IsMatch(script.Text,@"(?m)^@[1-4] ")?1:0);
    }
    Task SaveText(){
        using var d=new SaveFileDialog{Filter="Kịch bản|*.txt"};
        if(d.ShowDialog()==DialogResult.OK)File.WriteAllText(d.FileName,script.Text);
        return Task.CompletedTask;
    }
    async Task<string> Render(string text,string path,bool preview=false){
        if(string.IsNullOrWhiteSpace(text))throw new Exception("Hãy nhập lời đọc.");
        if(ids.Any(string.IsNullOrEmpty))throw new Exception("Chưa nạp được danh sách giọng.");
        var speakers=ids.Select(id=>new{id}).ToArray();
        if(preview)speakers[0]=new{id=ids[role]};
        return await Call<string>(new{op="render",text,output=path,voices=speakers,gap=(int)gap.Value,speed=speed.Value/100.0,dictionary});
    }
    async Task Preview(){
        if(voices.SelectedIndex<0)throw new Exception("Hãy chọn một giọng trong danh sách.");
        string text=script.SelectedText.Trim();
        if(text.Length==0)text="Xin chào bạn. Đây là giọng đọc thử của Phòng thu âm Việt.";
        text=Regex.Replace(text,@"(?m)^@[1-4] +","");
        var file=await Render(text.Substring(0,Math.Min(200,text.Length)),Path.Combine(temp,Guid.NewGuid()+".wav"),true);
        Play(file);
    }
    void Remember(string path){
        last=path;listen.Enabled=true;history.Insert(0,path);status.Text="Đã xuất  ·  "+Path.GetFileName(path);
    }
    async Task Export(){
        if(string.IsNullOrWhiteSpace(script.Text))throw new Exception("Nhập văn bản hoặc mở PDF / TXT trước.");
        using var d=new SaveFileDialog{Filter="WAV và phụ đề SRT|*.wav",FileName="Ban-thu-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".wav"};
        if(d.ShowDialog()==DialogResult.OK)Remember(await Render(script.Text,d.FileName));
    }
    async Task Batch(){
        using var files=new OpenFileDialog{Multiselect=true,Filter="PDF và TXT|*.pdf;*.txt"};
        using var dir=new FolderBrowserDialog{Description="Chọn nơi lưu các bản thu"};
        if(files.ShowDialog()!=DialogResult.OK||dir.ShowDialog()!=DialogResult.OK)return;
        int n=0;
        foreach(var path in files.FileNames){
            status.Text=$"Đang đọc {++n}/{files.FileNames.Length}   ·   "+Path.GetFileName(path);
            var body=await Call<string>(new{op="open",path});
            Remember(await Render(body,Path.Combine(dir.SelectedPath,Path.GetFileNameWithoutExtension(path)+"-"+n+".wav")));
        }
        status.Text=$"Đã tạo {n} bản thu.";
    }
    void EndPlayback(){
        playTimer.Stop();
        player?.Stop();player?.Dispose();player=null;reader?.Dispose();reader=null;
        stop.Enabled=working;
    }
    void Play(string path){
        EndPlayback();
        try{
            reader=new WaveFileReader(path);
            player=new WaveOutEvent();player.Init(reader);player.Volume=volume.Value/100f;
            strip.LoadAudio(reader);player.Play();playTimer.Start();stop.Enabled=true;
        }catch(Exception e){EndPlayback();MessageBox.Show(this,e.Message,Title);}
    }
    void Stop(){
        EndPlayback();
        try{if(active is {HasExited:false})active.Kill();}catch(InvalidOperationException){}
    }
    async Task Busy(Func<Task> action){
        if(working)return;
        working=true;EndPlayback();workspace.Enabled=false;listen.Enabled=false;stop.Enabled=true;status.Text="Đang xử lý…";
        try{await action();if(status.Text=="Đang xử lý…")Ready();}
        catch(Exception e){if(!IsDisposed){status.Text="Chưa hoàn thành";MessageBox.Show(this,e.Message,Title);}}
        finally{working=false;active=null;if(!IsDisposed){workspace.Enabled=true;stop.Enabled=player!=null;listen.Enabled=last!=null;}}
    }
    sealed class WaveStrip:Control{
        readonly float[] levels=new float[36];
        public double Progress;
        public WaveStrip(){DoubleBuffered=true;Dock=DockStyle.Fill;}
        public void LoadAudio(WaveFileReader r){
            var buffer=new byte[512];
            for(int i=0;i<levels.Length;i++){
                r.Position=(r.Length/levels.Length*i)/2*2;
                int n=r.Read(buffer,0,buffer.Length);int peak=0;
                for(int j=0;j+1<n;j+=2)peak=Math.Max(peak,Math.Abs((int)BitConverter.ToInt16(buffer,j)));
                levels[i]=(float)Math.Sqrt(peak/32768.0);
            }
            r.Position=0;Progress=0;Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e){
            using var filled=new SolidBrush(Teal);using var rest=new SolidBrush(Color.FromArgb(164,214,204));
            for(int i=0;i<levels.Length;i++){
                int h=3+(int)(levels[i]*(Height-4));
                e.Graphics.FillRectangle(i<Progress*levels.Length?filled:rest,i*Width/levels.Length,(Height-h)/2,3,h);
            }
        }
    }

    void Capture(Control panel,string file){
        using var shot=new Bitmap(panel.Width,panel.Height);
        panel.DrawToBitmap(shot,new Rectangle(Point.Empty,panel.Size));
        shot.Save(Path.Combine(Path.GetTempPath(),file),System.Drawing.Imaging.ImageFormat.Png);
    }
    async Task Smoke(){
        try{
            if(!File.ReadAllText(Terms).Contains("Phiên bản điều khoản "+Version))throw new Exception("Terms mismatch");
            await RefreshLibrary();
            script.Text="Xin chào, đây là Phòng thu âm Việt.\r\n\r\nHãy chọn một giọng đọc ở bên phải, sau đó nghe thử đoạn văn này. Bạn có thể mở tài liệu PDF hoặc chuyển sang hội thoại để phân vai.";
            var path=Path.Combine(temp,"demo.wav");
            var result=await Render("Xin chào Việt Nam.",path);
            if(new FileInfo(result).Length<5000)throw new Exception("No WAV");
            using(var r=new WaveFileReader(path))strip.LoadAudio(r);
            Remember(result);Ready();await Task.Delay(120);
            Capture(main,"studio-screen.png");
            Mode(1);SelectRole(1);Filter(3);Mode(0);
            CloneDialog();
            Environment.ExitCode=0;
        }catch(Exception ex){
            File.WriteAllText(Path.Combine(Path.GetTempPath(),"studio-check.txt"),ex.ToString());
            Environment.ExitCode=1;
        }finally{Close();}
    }
    async Task<T> Call<T>(object payload) {
        string root=AppContext.BaseDirectory;
        string runtime=Path.Combine(root,"runtime","python.exe");
        var start=new ProcessStartInfo(File.Exists(runtime) ? runtime : Path.Combine(root,"env","Scripts","python.exe")) {
            WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
            RedirectStandardOutput=true,RedirectStandardError=true,StandardErrorEncoding=Encoding.UTF8,
            StandardOutputEncoding=Encoding.UTF8,
            Arguments="-I -B -X utf8 worker.py"
        };
        using var proc=Process.Start(start) ?? throw new Exception("Không chạy được lõi giọng nói.");
        active=proc;
        cancel.Enabled=true;
        var output=proc.StandardOutput.ReadToEndAsync();
        var errors=proc.StandardError.ReadToEndAsync();
#if NETFRAMEWORK
        var json = new JavaScriptSerializer { MaxJsonLength = 8_000_000 };
        byte[] request=Encoding.UTF8.GetBytes(json.Serialize(payload));
#else
        byte[] request=JsonSerializer.SerializeToUtf8Bytes(payload);
#endif
        await proc.StandardInput.BaseStream.WriteAsync(request,0,request.Length);
        proc.StandardInput.Close();
        await Task.Run(() => proc.WaitForExit());
        var err=(await errors).Trim();
        if(proc.ExitCode!=0) throw new Exception(err.Length==0?"Đã dừng.":err.Substring(Math.Max(0,err.Length-900)));
#if NETFRAMEWORK
        return json.Deserialize<T>(await output)!;
#else
        return JsonSerializer.Deserialize<T>(await output)!;
#endif
    }
}
