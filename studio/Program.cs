using System.Diagnostics;
using System.Text;
using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
#if NETFRAMEWORK
using System.Web.Script.Serialization;
#else
using System.Text.Json;
#endif

internal sealed class Studio : Form
{
    [STAThread]
    static void Main(string[] args) {
#if NETFRAMEWORK
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
#else
        ApplicationConfiguration.Initialize();
#endif
        using var studio = new Studio();
        if (args.Length == 1 && args[0] == "--check-voices") {
            studio.Load += async (_,_) => {
                try {
                    var list = await studio.Call<string[][]>(new {op="voices"});
                    if(list.Length==0) throw new Exception("No voices");
                    var path = Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".wav");
                    var result = await studio.Call<string>(new {op="render",voices=new[]{ new {id=list[0][1]} },
                        text="Xin chào Việt Nam.",gap=200,consent=false,output=path});
                    if(!File.Exists(result) || new FileInfo(result).Length < 5000)
                        throw new Exception("No WAV");
                    File.Delete(result);
                    File.Delete(Path.ChangeExtension(result,".srt"));
                    Environment.ExitCode = 0;
                } catch (Exception ex) {
                    File.WriteAllText(Path.Combine(Path.GetTempPath(),"studio-check.txt"),ex.ToString());
                    Environment.ExitCode = 1;
                } finally { studio.Close(); }
            };
            studio.checkOnly=true;
        }
        Application.Run(studio);
    }

    sealed class Voice {
        public readonly string Label;
        public readonly string? Id, Ref;
        public Voice(string label,string? id,string? reference) {
            Label=label; Id=id; Ref=reference;
        }
        public override string ToString() => Label;
    }
    readonly TextBox script = new() {
        Multiline=true, AcceptsReturn=true, ScrollBars=ScrollBars.Vertical, Dock=DockStyle.Fill,
        MaxLength=500000, Font=new Font("Segoe UI", 13)
    };
    readonly ComboBox[] roles = new ComboBox[4];
    readonly Label status = new() { AutoSize=true, Text="Đang nạp giọng…" };
    readonly NumericUpDown pause = new() { Minimum=0, Maximum=3000, Increment=50, Value=350, Width=80 };
    readonly CheckBox consent = new() { Text="Tôi có quyền sử dụng các giọng mẫu đã chọn", AutoSize=true };
    readonly Button cancel = new() { Text="Dừng", Enabled=false };
    readonly TableLayoutPanel body = new() { Dock=DockStyle.Fill, ColumnCount=1, RowCount=5 };
    Process? active;
    bool checkOnly;
    string? last;

    public Studio() {
        Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Text="Phòng thu âm tiếng Việt   •   Long Ngo";
        Font=new Font("Segoe UI", 10);
        BackColor=Color.FromArgb(241,245,249);
        ForeColor=Color.FromArgb(22,49,70);
        Size=new Size(980,740);
        MinimumSize=new Size(820,620);
        Padding=new Padding(18);
        var foot=new FlowLayoutPanel { Dock=DockStyle.Bottom, AutoSize=true, Padding=new Padding(0,8,0,0) };
        foot.Controls.AddRange([cancel,status]);
        Controls.Add(body);
        Controls.Add(foot);
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        for(int i=0;i<5;i++) body.RowStyles.Add(i==2 ? new RowStyle(SizeType.Percent,100) : new RowStyle(SizeType.AutoSize));
        body.Controls.Add(new Label {Text="PHÒNG THU   /   Tiếng Việt     •     CPU     •     48 kHz", AutoSize=true,
            Font=new Font("Segoe UI",15,FontStyle.Bold)},0,0);
        var bar=Row(1);
        Add(bar,"Mở PDF / TXT", async () => {
            using var d=new OpenFileDialog {Filter="Tài liệu|*.pdf;*.txt"};
            if(d.ShowDialog()!=DialogResult.OK) return;
            if(script.TextLength>0 && MessageBox.Show("Thay nội dung đang soạn?",Text,MessageBoxButtons.YesNo)!=DialogResult.Yes) return;
            script.Text=await Call<string>(new {op="open",path=d.FileName});
        });
        Add(bar,"Lưu TXT", () => {
            using var d=new SaveFileDialog {Filter="Kịch bản|*.txt"};
            if(d.ShowDialog()==DialogResult.OK) File.WriteAllText(d.FileName,script.Text);
            return Task.CompletedTask;
        });
        bar.Controls.Add(new Label {AutoSize=true,Text="Đầu dòng ghi @1 đến @4 và dấu cách để đổi vai.",Padding=new Padding(5,7,0,0)});
        body.Controls.Add(script,0,2);
        var voices=Row(3);
        for(int i=0;i<4;i++) {
            int index=i;
            var box=roles[i]=new ComboBox {Width=230, DropDownStyle=ComboBoxStyle.DropDownList, DropDownWidth=420};
            var group=new FlowLayoutPanel {AutoSize=true,WrapContents=false};
            group.Controls.Add(new Label {Text=$"@{i+1}",AutoSize=true});
            group.Controls.Add(box);
            Add(group,"Mẫu WAV", () => {
                using var d=new OpenFileDialog {Filter="Giọng mẫu 3–8 giây|*.wav"};
                if(d.ShowDialog()==DialogResult.OK) {
                    var item=new Voice(Path.GetFileName(d.FileName),null,d.FileName);
                    roles[index].Items.Add(item);
                    box.SelectedItem=item;
                    consent.Checked=false;
                }
                return Task.CompletedTask;
            });
            voices.Controls.Add(group);
        }
        var export=Row(4);
        export.Controls.AddRange([consent,new Label {Text="Nghỉ (ms)",AutoSize=true},pause]);
        Add(export,"Xuất WAV + SRT",async () => {
            using var d=new SaveFileDialog {Filter="Âm thanh|*.wav", FileName="Ban-thu-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".wav"};
            if(d.ShowDialog()!=DialogResult.OK) return;
            var voices=roles.Select(b => b.SelectedItem is Voice v ? new {id=v.Id, @ref=v.Ref} : null).ToArray();
            last=await Call<string>(new {op="render",voices,text=script.Text,gap=(int)pause.Value,consent=consent.Checked,output=d.FileName});
            status.Text="Đã xuất "+Path.GetFileName(last);
        });
        Add(export,"Nghe lại",() => {
            if(last!=null && File.Exists(last)) Process.Start(new ProcessStartInfo(last){UseShellExecute=true});
            else status.Text="Chưa có bản thu trong phiên này.";
            return Task.CompletedTask;
        });
        cancel.Click+=(_,_)=>Stop();
        FormClosing+=(_,_)=>Stop();
        Shown+=async (_,_)=>{ if(checkOnly) return; await Busy(async () => {
            var list=await Call<string[][]>(new {op="voices"});
            if(list.Length==0) throw new Exception("Thiếu giọng cài sẵn.");
            for(int i=0;i<roles.Length;i++){
                foreach(var pair in list) roles[i].Items.Add(new Voice(pair[0],pair[1],null));
                roles[i].SelectedIndex=i%list.Length;
            }
        }); };
    }

    FlowLayoutPanel Row(int index) {
        var row=new FlowLayoutPanel {Dock=DockStyle.Fill,AutoSize=true,Padding=new Padding(0,6,0,6)};
        body.Controls.Add(row,0,index);
        return row;
    }
    void Add(Control row,string text,Func<Task> action) {
        var b=new Button {Text=text,AutoSize=true,BackColor=Color.Teal,ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
        b.Click+=async (_,_)=>await Busy(action);
        row.Controls.Add(b);
    }
    void Stop(){
        try { if(active is {HasExited:false}) active.Kill(); }
        catch(InvalidOperationException) { }
    }
    async Task Busy(Func<Task> action) {
        body.Enabled=false;
        status.Text="Đang xử lý…";
        try {
            await action();
            if(status.Text=="Đang xử lý…") status.Text="Sẵn sàng";
        } catch(Exception e) {
            if(!IsDisposed) {
                status.Text="Tác vụ chưa hoàn thành.";
                MessageBox.Show(this,e.Message,Text);
            }
        } finally { if(!IsDisposed) { body.Enabled=true; cancel.Enabled=false; } active=null; }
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
