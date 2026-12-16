using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Security.Cryptography;
using Microsoft.Win32;
using NAudio.Wave;

internal sealed partial class Studio
{
    static Form Dialog(string caption,int width=660,int height=460)=>new Form{
        Text=caption,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(width,height),Font=Face(),
        ForeColor=Ink,BackColor=White,Padding=new Padding(22),MinimizeBox=false,MaximizeBox=false,
        ShowInTaskbar=false,MinimumSize=new Size(Math.Min(width,590),Math.Min(height,380))};
    const string RegPath=@"Software\LongNgo\PhongThuAmViet";
    static string TermsHash(){
        using var hash=SHA256.Create();
        return BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(Terms))).Replace("-","");
    }
    bool AcceptTerms(){
        using var key=Registry.CurrentUser.CreateSubKey(RegPath);
        var digest=TermsHash();
        if(string.Equals(key.GetValue("TermsHash") as string,digest,StringComparison.OrdinalIgnoreCase))return true;
        if(!ShowTerms(true))return false;
        key.SetValue("TermsHash",digest);
        return true;
    }
    bool ShowTerms(bool ask){
        using var d=Dialog(Title,760,580);
        var panel=Grid(1,3);Rows(panel,52,0,50);
        panel.Controls.Add(LabelOf("Điều khoản sử dụng    ·    Phiên bản "+Version,15,true),0,0);
        panel.Controls.Add(new RichTextBox{Text=File.ReadAllText(Terms),ReadOnly=true,DetectUrls=false,BackColor=Mist,ForeColor=Ink,
            BorderStyle=BorderStyle.None,Font=Face(11),Dock=DockStyle.Fill},0,1);
        var buttons=Row();
        if(ask)buttons.Controls.Add(ActionBtn("Tôi đồng ý",150,()=>d.DialogResult=DialogResult.OK,true));
        buttons.Controls.Add(ActionBtn(ask?"Không đồng ý":"Đóng",150,()=>d.DialogResult=DialogResult.Cancel));
        panel.Controls.Add(buttons,0,2);d.Controls.Add(panel);
        return (ask?d.ShowDialog():d.ShowDialog(this))==DialogResult.OK;
    }
    void About(){
        MessageBox.Show(this,"Phòng thu âm Việt 0.3.0   ·   Long Ngo\n\nVieNeu Turbo INT8   ·   MOSS   ·   CPU\nÂm thanh mono PCM 16 bit, 48 kHz\n\nMã mới MIT   ·   Mã kế thừa Apache-2.0\nCIT Voice Studio, VieNeu-TTS, NAudio\n\nGiọng đọc được tạo bằng AI. Giữ nguyên nhãn khi chia sẻ.\n\nDữ liệu cục bộ\n"+Home,Title);
    }
    void EditDictionary(){
        using var d=Dialog("Từ điển phát âm");var grid=Grid(1,3);Rows(grid,52,0,48);
        var box=new TextBox{Multiline=true,ScrollBars=ScrollBars.Vertical,Text=dictionary,Dock=DockStyle.Fill,Font=Face(12),MaxLength=8000};
        grid.Controls.Add(LabelOf("Mỗi dòng viết theo mẫu  TP.HCM=Thành phố Hồ Chí Minh"),0,0);
        grid.Controls.Add(box,0,1);
        grid.Controls.Add(ActionBtn("Lưu từ điển",140,()=>{
            try {
                if(box.Lines.Any(s=>s.Trim()!="" && (s.Split('=').Length!=2 || s.Split('=').Any(string.IsNullOrWhiteSpace))))throw new Exception("Mỗi dòng cần một từ và một cách đọc, ngăn bằng dấu =.");
                File.WriteAllText(Path.Combine(Home,"dictionary.txt"),box.Text);dictionary=box.Text;d.Close();
            }catch(Exception e){MessageBox.Show(d,e.Message);}
        },true),0,2);
        d.Controls.Add(grid);d.ShowDialog(this);
    }
    void ShowHistory(){
        using var d=Dialog("Bản đã tạo trong phiên này");
        var grid=Grid(1,3);Rows(grid,44,0,48);
        var items=new ListBox{Dock=DockStyle.Fill,HorizontalScrollbar=true,Font=Face(11)};
        items.Items.AddRange(history.ToArray());if(items.Items.Count>0)items.SelectedIndex=0;
        grid.Controls.Add(LabelOf(history.Count==0?"Chưa có bản thu nào trong phiên này.":"Chọn bản thu để nghe lại",12,true),0,0);
        grid.Controls.Add(items,0,1);
        grid.Controls.Add(ActionBtn("▶  Phát",110,()=>{if(items.SelectedItem is string file){last=file;d.Close();Play(file);}},true),0,2);
        d.Controls.Add(grid);d.ShowDialog(this);
    }
    void Settings(){
        using var d=Dialog("Cài đặt phiên thu",620,310);
        var grid=Grid(2,4);Cols(grid,240,0);Rows(grid,58,58,58,55);
        NumericUpDown Field(int row,string label,decimal value,int min,int max){
            grid.Controls.Add(LabelOf(label,10,true),0,row);
            var field=new NumericUpDown{Minimum=min,Maximum=max,Value=value,Width=145,Font=Face(11)};
            grid.Controls.Add(field,1,row);return field;
        }
        var s=Field(0,"Tốc độ đọc (%)",speed.Value,80,125);
        var g=Field(1,"Khoảng nghỉ (ms)",gap.Value,0,3000);
        var v=Field(2,"Âm lượng nghe lại (%)",volume.Value,0,100);
        grid.Controls.Add(ActionBtn("Áp dụng",126,()=>{speed.Value=(int)s.Value;gap.Value=g.Value;volume.Value=(int)v.Value;d.Close();},true),1,3);
        d.Controls.Add(grid);d.ShowDialog(this);
    }
    async Task DeleteVoice(){
        if(!(voices.SelectedItem is string[] v)||v[2]=="")throw new Exception("Chọn một giọng trong nhóm Của tôi.");
        if(MessageBox.Show(this,"Xóa dữ liệu giọng “"+v[0]+"” và cam kết đi kèm?\nCác bản thu đã xuất vẫn được giữ.",Title,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        await Call<bool>(new{op="delete",id=v[1]});await RefreshLibrary();Filter(3);
    }
    static void Decode(string path,string wav){
        if(new FileInfo(path).Length>32*1024*1024)throw new Exception("Tệp mẫu vượt 32 MiB.");
        using var src=new MediaFoundationReader(path);
        if(src.WaveFormat.Channels>2 || src.WaveFormat.SampleRate>192000)throw new Exception("Cần âm thanh mono hoặc stereo.");
        using var dest=new WaveFileWriter(wav,src.WaveFormat);
        int max=src.WaveFormat.AverageBytesPerSecond*8;
        byte[] buf=new byte[src.WaveFormat.BlockAlign*4096];
        int n;
        while((n=src.Read(buf,0,buf.Length))>0){
            if(dest.Length+n>max+src.WaveFormat.AverageBytesPerSecond/10)throw new Exception("Chọn đoạn mẫu 3–8 giây.");
            dest.Write(buf,0,Math.Min(n,max-(int)dest.Length));
        }
        if(dest.Length<src.WaveFormat.AverageBytesPerSecond*3)throw new Exception("Mẫu ngắn hơn 3 giây.");
    }
    void CloneDialog(){
        if(working)return;
        EndPlayback();
        using var d=Dialog("Nhân bản giọng  ·  Long Ngo",700,510);
        d.FormBorderStyle=FormBorderStyle.FixedDialog;
        var grid=Grid(1,7);Rows(grid,44,80,0,56,42,44,46);d.Controls.Add(grid);
        var consent=new CheckBox{Text=Pledge,Dock=DockStyle.Fill,BackColor=Pale,Padding=new Padding(12,4,10,4),Font=Face(10,true),ForeColor=Teal};
        var panel=Row();panel.Enabled=false;
        var name=new TextBox{MaxLength=48,Width=410,Font=Face(12),Enabled=false};
        var note=LabelOf("Một người nói tự nhiên trong 3–8 giây. Không cần đọc lời cam kết.\nMẫu ghi âm hoặc tệp tải vào không xác minh danh tính người nói.");
        var sample=LabelOf("Chưa có mẫu. Hãy xác nhận quyền sử dụng trước.",10,true);
        var save=Btn("Lưu giọng",140,true);var record=Btn("Thu micro",130);
        var upload=Btn("Chọn tệp âm thanh",165);var hear=Btn("▶  Nghe thử",130);
        var close=Btn("Đóng",94);var actions=Row();actions.Controls.AddRange(new Control[]{save,close});
        panel.Controls.AddRange(new Control[]{record,upload,hear});
        grid.Controls.Add(LabelOf("Nhân bản giọng",17,true),0,0);grid.Controls.Add(consent,0,1);
        grid.Controls.Add(note,0,2);grid.Controls.Add(panel,0,3);grid.Controls.Add(sample,0,4);
        var naming=Row();naming.Controls.Add(Inline("Tên giọng",104));naming.Controls.Add(name);grid.Controls.Add(naming,0,5);
        grid.Controls.Add(actions,0,6);
        string wav=Path.Combine(temp,Guid.NewGuid()+".wav"),source="";
        WaveInEvent? mic=null;
        WaveFileWriter? writer=null;
        using var timer=new Timer{Interval=100};
        bool saving=false,discard=false;
        DateTime start=DateTime.UtcNow;
        void State(){
            panel.Enabled=name.Enabled=consent.Checked&&!saving;
            hear.Enabled=source!="" && mic==null;
            save.Enabled=panel.Enabled&&hear.Enabled&&name.Text.Trim().Length>0;
            upload.Enabled=mic==null;
            consent.Enabled=close.Enabled=!saving&&mic==null;
        }
        void Reset(){
            EndPlayback();source="";if(File.Exists(wav))File.Delete(wav);
            sample.Text=consent.Checked?"Chọn WAV, MP3, M4A hoặc thu micro.":"Chưa xác nhận quyền sử dụng.";
            State();
        }
        consent.CheckedChanged+=(_,_)=>Reset();name.TextChanged+=(_,_)=>State();
        close.Click+=(_,_)=>d.Close();
        hear.Click+=(_,_)=>{if(consent.Checked && source!="")Play(wav);};
        upload.Click+=(_,_)=>{
            if(!consent.Checked)return;
            using var f=new OpenFileDialog{Filter="Giọng mẫu|*.mp3;*.m4a;*.wav"};
            if(f.ShowDialog(d)!=DialogResult.OK)return;
            try{
                Reset();Decode(f.FileName,wav);
                source=Path.GetExtension(f.FileName).TrimStart('.').ToUpperInvariant();
                sample.Text=source+"   ·   "+Path.GetFileName(f.FileName);
                State();
            }catch(Exception e){Reset();MessageBox.Show(d,e.Message,"Không đọc được mẫu");}
        };
        void StopMic(){
            timer.Stop();record.Enabled=false;mic?.StopRecording();
        }
        timer.Tick+=(_,_)=>{
            var sec=(DateTime.UtcNow-start).TotalSeconds;
            sample.Text=$"Đang thu   {sec:0.0} / 8 giây";
            if(sec>=8)StopMic();
        };
        record.Click+=(_,_)=>{
            if(!consent.Checked)return;
            if(mic!=null){StopMic();return;}
            try{
                Reset();
                if(WaveInEvent.DeviceCount==0)throw new Exception("Chưa tìm thấy micro.");
                mic=new WaveInEvent{WaveFormat=new WaveFormat(44100,16,1),BufferMilliseconds=50};
                writer=new WaveFileWriter(wav,mic.WaveFormat);
                var sink=writer;
                mic.DataAvailable+=(_,a)=>{
                    int available=44100*2*8-(int)sink.Length;
                    if(available>0)sink.Write(a.Buffer,0,Math.Min(available,a.BytesRecorded));
                };
                mic.RecordingStopped+=(_,a)=>{
                    writer?.Dispose();writer=null;mic?.Dispose();mic=null;
                    record.Text="Thu micro";record.Enabled=true;
                    if(discard){d.Close();return;}
                    if(a.Exception!=null || new FileInfo(wav).Length<44100*2*3+44){
                        Reset();sample.Text=a.Exception?.Message??"Cần thu ít nhất 3 giây.";
                    }else{source="Micro";sample.Text="Đã thu xong. Nghe lại trước khi lưu.";State();}
                };
                mic.StartRecording();start=DateTime.UtcNow;timer.Start();record.Text="Dừng thu";State();
            }catch(Exception e){
                writer?.Dispose();writer=null;mic?.Dispose();mic=null;Reset();MessageBox.Show(d,e.Message);
            }
        };
        save.Click+=async(_,_)=>{
            if(!consent.Checked || !save.Enabled)return;
            saving=true;State();EndPlayback();sample.Text="Đang tạo hồ sơ giọng…";
            try{
                var key=await Call<string>(new{op="enroll",name=name.Text.Trim(),source,sample=wav,pledge=consent.Text,consent=consent.Checked,version=Version});
                ids[role]=key;
                saving=false;consent.Checked=false;d.DialogResult=DialogResult.OK;
            }catch(Exception ex){saving=false;State();sample.Text="Chưa lưu giọng.";MessageBox.Show(d,ex.Message,Title);}
            finally{active=null;stop.Enabled=false;}
        };
        d.FormClosing+=(_,a)=>{
            if(saving)a.Cancel=true;
            else if(mic!=null){discard=true;a.Cancel=true;StopMic();}
        };
        State();
        if(panel.Enabled||hear.Enabled||save.Enabled)throw new InvalidOperationException("Consent gate error");
        if(checking){
            d.Shown+=(_,_)=>{
                Capture(d,"consent-screen.png");
                consent.Checked=true;
                if(!panel.Enabled||!upload.Enabled||!record.Enabled)throw new Exception("Consent enable failed");
                consent.Checked=false;
                if(panel.Enabled||save.Enabled)throw new Exception("Consent reset failed");
                d.Close();
            };
        }
        var result=d.ShowDialog(this);Reset();
        if(result==DialogResult.OK)_=Busy(async()=>{await RefreshLibrary();Filter(3);});
    }
}
