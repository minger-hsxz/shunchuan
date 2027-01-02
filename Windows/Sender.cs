using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Security.Cryptography;

class Sender:Form {
 public class Item {
 public string path,id=Guid.NewGuid().ToString("N");
 public int batch,pos,total; public long stamp;
 public override string ToString(){return string.Format("第 {0} 批     {1}/{2}       {3}",batch,pos,total,Path.GetFileName(path));}
 }
 Queue<Item> queue=new Queue<Item>();
 int batches,done,port;
 string sent="",owner="",pin;
 ListBox list=new ListBox{Dock=DockStyle.Fill,HorizontalScrollbar=true,SelectionMode=SelectionMode.MultiExtended};
 Label status=new Label{Dock=DockStyle.Bottom,Height=45,TextAlign=ContentAlignment.MiddleLeft};
 TcpListener server=new TcpListener(IPAddress.Any,0);
 static string Key(string p){return Regex.Replace(Path.GetFileName(p),"[0-9]+",m=>{
 string n=m.Value.TrimStart('0');return n.Length.ToString("D5")+n;});}

 public class State { public Item[] items; public int batches,done; public long last; public bool ordered; }
 long last; bool ordered; string StatePath {get{return Path.Combine(Path.GetDirectoryName(config),"paste-queue.json");}}
 JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=int.MaxValue};}
 void Restore(){
 if(!File.Exists(StatePath))return;
 var data=Json().Deserialize<State>(File.ReadAllText(StatePath));
 foreach(var item in data.items){
 if(item==null||string.IsNullOrEmpty(item.path)||!Path.IsPathRooted(item.path))throw new IOException("队列记录无效");
 item.id=Guid.NewGuid().ToString("N");queue.Enqueue(item);
 }
 last=data.last;ordered=data.ordered;batches=data.batches;done=data.done;
 }
 string warning="";
 bool SaveState(){
 try{
 string path=StatePath,tmp=path+".tmp";
 Directory.CreateDirectory(Path.GetDirectoryName(path));
 var bytes=Encoding.UTF8.GetBytes(Json().Serialize(new State{last=last,ordered=ordered,items=queue.ToArray(),batches=batches,done=done}));
 using(var f=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None)){
 f.Write(bytes,0,bytes.Length);f.Flush(true);}
 if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
 warning="";return true;
 }catch(Exception ex){warning="队列未保存，请勿退出。如磁盘空间不足请清理。"+ex.Message;return false;}
 }
 void AddFiles(string[] paths){
 var a=paths.Where(IsMedia).OrderBy(Key,StringComparer.OrdinalIgnoreCase).ThenBy(p=>p,StringComparer.Ordinal).ToArray();
 if(a.Length!=paths.Length){MessageBox.Show("包含不支持的格式或目录，本批未加入。请选择图片或 MP4、MOV、M4V 视频。");return;}
 if(a.Length==0)return;
 lock(queue){
 batches++;
 for(int i=0;i<a.Length;i++)queue.Enqueue(new Item{path=Path.GetFullPath(a[i]),batch=batches,pos=i+1,total=a.Length});
 SaveState();
 }RefreshQueue();
 }


 static bool IsMedia(string p){return File.Exists(p)&&Regex.IsMatch(p,@"\.(jpg|jpeg|png|gif|heic|heif|webp|tiff?|bmp|mp4|mov|m4v)$",RegexOptions.IgnoreCase);}
 readonly string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ShunChuan","folder.txt");
 string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"ShunChuan");
 Label location=new Label{Dock=DockStyle.Fill,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};
 bool copying;
 void SetFolder(string path){
 Directory.CreateDirectory(path);
 Directory.CreateDirectory(Path.GetDirectoryName(config));
 File.WriteAllText(config,path);
 folder=path;ShowFolder();
 }
 void ShowFolder(){location.Text="粘贴存至  "+folder;}
 void ChooseFolder(){
 using(var dlg=new FolderBrowserDialog{Description="选择粘贴副本的保存目录，清空队列不会删除这些文件",SelectedPath=folder}){
 if(dlg.ShowDialog(this)!=DialogResult.OK)return;
 try{SetFolder(dlg.SelectedPath);}catch(Exception ex){MessageBox.Show(ex.Message);}
 }}
 protected override bool ProcessCmdKey(ref Message msg,Keys key){
 if(key==(Keys.Control|Keys.V)){PasteMedia();return true;}
 return base.ProcessCmdKey(ref msg,key);
 }
 static string[] Store(string root,string[] files,byte[] image){
 if(files.Length>0&&!files.All(IsMedia))throw new IOException("有不支持的文件或目录，本批未加入。");
 string dest=Path.Combine(root,DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,6));
 Directory.CreateDirectory(dest);
 if(image!=null){
 var path=Path.Combine(dest,"截图_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".png");
 using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write))stream.Write(image,0,image.Length);
 return new[]{path};
 }
 var paths=new List<string>();
 foreach(string src in files){
 string path=Path.Combine(dest,Path.GetFileName(src));
 for(int n=2;File.Exists(path);n++)path=Path.Combine(dest,Path.GetFileNameWithoutExtension(src)+" ("+n+")"+Path.GetExtension(src));
 File.Copy(src,path,false);paths.Add(path);
 }
 return paths.ToArray();
 }
 void PasteMedia(){
 if(copying)return;
 try{
 string[] files=new string[0];byte[] image=null;
 if(Clipboard.ContainsFileDropList())files=Clipboard.GetFileDropList().Cast<string>().ToArray();
 else if(Clipboard.ContainsData("PNG")||Clipboard.ContainsImage()){
 using(var ms=new MemoryStream()){
 var png=Clipboard.GetData("PNG") as Stream;
 if(png!=null){using(png){if(png.CanSeek)png.Position=0;png.CopyTo(ms);}}
 else using(var bitmap=Clipboard.GetImage()){
 if(bitmap==null)throw new IOException("无法读取图片，请改为复制文件。");
 bitmap.Save(ms,System.Drawing.Imaging.ImageFormat.Png);}
 image=ms.ToArray();
 }}
 if(files.Length==0&&(image==null||image.Length==0)){MessageBox.Show("请先复制图片、截图或视频文件。");return;}
 var worker=new System.ComponentModel.BackgroundWorker();
 worker.DoWork+=(sender,e)=>e.Result=Store(folder,files,image);
 worker.RunWorkerCompleted+=(sender,e)=>{
 copying=false;Enabled=true;UseWaitCursor=false;ShowFolder();
 if(e.Error!=null)MessageBox.Show("本批未加入，临时目录可能已有部分副本。"+e.Error.Message);
 else AddFiles((string[])e.Result);
 worker.Dispose();
 };
 copying=true;Enabled=false;UseWaitCursor=true;location.Text="正在复制到 "+folder+"，完成后再扫码…";
 worker.RunWorkerAsync();
 }catch(Exception ex){MessageBox.Show("粘贴失败："+ex.Message);}
 }
 void RemovePending(bool all){
 Item[] targets;
 lock(queue){targets=all?queue.ToArray():list.SelectedItems.Cast<Item>().ToArray();}
 if(targets.Length==0&&(!all||done==0)){MessageBox.Show(all?"没有待传项目。":"请先选择要移除的项目，可按 Ctrl 或 Shift 多选。");return;}
 if(MessageBox.Show(this,(all?"清空":"移除选中的 ")+targets.Length+" 个待传项目？电脑原文件和手机相册均保留。已开始下载的文件可能仍会保存。若手机正在接收，请停止快捷指令后重新扫码。","顺传",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
 Drop(targets,all);RefreshQueue();
 }
 void Drop(Item[] targets,bool all){
 lock(queue){
 var remove=new HashSet<Item>(targets);
 var keep=queue.Where(v=>!remove.Contains(v)).ToArray();
 queue.Clear();
 foreach(var group in keep.GroupBy(v=>v.batch)){
 int i=0;int n=group.Count();
 foreach(var v in group){v.pos=++i;v.total=n;queue.Enqueue(v);}
 }
 if(queue.Count==0||queue.Peek().id!=sent)sent="";
 if(all&&queue.Count==0){done=batches=0;owner="";}
 SaveState();
 }}
 void RefreshQueue(){
 lock(queue){
 var selected=list.SelectedItems.Cast<Item>().ToArray();list.BeginUpdate();list.Items.Clear();list.Items.AddRange(queue.Cast<object>().ToArray());foreach(var v in selected)if(list.Items.Contains(v))list.SelectedItems.Add(v);list.EndUpdate();
 status.Text=(owner==""?"等待手机连接":"已连接")+"     |     待保存 "+queue.Count+"     已保存 "+done+"     ·     队列自动保存，原文件请勿移动";
 if(warning!="")status.Text=warning;
 status.ForeColor=warning==""?Color.Black:Color.Firebrick;
 }}
 Sender(string[] args){
 Text="顺传";ClientSize=new Size(940,660);MinimumSize=new Size(850,620);
 Font=new Font("Microsoft YaHei UI",10);BackColor=Color.White;Padding=new Padding(22);AllowDrop=true;
 pin=Guid.NewGuid().ToString("N").Substring(0,22);
 server.Start();port=((IPEndPoint)server.LocalEndpoint).Port;
 Func<string[]> hosts=()=>System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==System.Net.NetworkInformation.OperationalStatus.Up).SelectMany(n=>n.GetIPProperties().UnicastAddresses).Select(a=>a.Address).Distinct().Where(x=>x.AddressFamily==AddressFamily.InterNetwork&&!IPAddress.IsLoopback(x)).Select(x=>x+":"+port).ToArray();
 var title=new Label{Text="顺传    /    iPhone 快捷指令版  ·  图片与视频",Dock=DockStyle.Top,Height=52,Font=new Font(Font.FontFamily,17,FontStyle.Bold),ForeColor=Color.Teal};
 var side=new Panel{Dock=DockStyle.Right,Width=245};
 var address=new ComboBox{Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList};
 var pic=new PictureBox{Dock=DockStyle.Top,Height=224,SizeMode=PictureBoxSizeMode.CenterImage};
 address.SelectedIndexChanged+=(s,e)=>{var old=pic.Image;pic.Image=QR.Make("http://"+address.Text+"/"+pin);if(old!=null)old.Dispose();};
 var renew=new Button{Text="刷新二维码并重新配对",Dock=DockStyle.Top,Height=40};
 Action reset=()=>{
 var previous=address.Text;
 var ips=hosts();
 lock(queue){owner=sent="";pin=Guid.NewGuid().ToString("N").Substring(0,22);
 foreach(var item in queue)item.id=Guid.NewGuid().ToString("N");}
 address.Items.Clear();if(pic.Image!=null){pic.Image.Dispose();pic.Image=null;}
 address.Items.AddRange(ips);
 if(ips.Length>0)address.SelectedIndex=Math.Max(0,Array.IndexOf(ips,previous));
 RefreshQueue();
 if(ips.Length==0)status.Text="未找到网络地址，联网后请刷新二维码。";
 };
 renew.Click+=(s,e)=>reset();
 side.Controls.Add(new Label{Dock=DockStyle.Fill,Text="卡住时先停止手机快捷指令，再刷新二维码重扫，待传队列保留。\r\n\r\n可拖入文件，每次一批。Ctrl / Shift 多选，Delete 移除。请在快捷指令中扫码接收。多网卡请先选择与手机同网段的地址。仅限可信网络，勿分享二维码。"});
 side.Controls.Add(renew);side.Controls.Add(pic);side.Controls.Add(address);
 var bar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=64,Padding=new Padding(0,10,0,0)};
 var add=new Button{Text="＋  添加图片或视频",Width=170,Height=38,BackColor=Color.Teal,ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
 add.Click+=(s,e)=>{using(var d=new OpenFileDialog{Multiselect=true,Filter="图片与视频|*.jpg;*.jpeg;*.png;*.gif;*.heic;*.heif;*.webp;*.tif;*.tiff;*.bmp;*.mp4;*.mov;*.m4v"})if(d.ShowDialog()==DialogResult.OK)AddFiles(d.FileNames);};
 var remove=new Button{Text="移除选中",Width=125,Height=38};
 var clear=new Button{Text="清空待传",Width=125,Height=38,ForeColor=Color.Firebrick};
 remove.Click+=(s,e)=>RemovePending(false);
 clear.Click+=(s,e)=>RemovePending(true);
 list.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Delete)RemovePending(false);};
 
 var paste=new Button{Text="粘贴  Ctrl+V",Width=136,Height=38};
 paste.Click+=(s,e)=>PasteMedia();
 bar.Controls.AddRange(new Control[]{add,paste,remove,clear});
 var row=new Panel{Dock=DockStyle.Top,Height=46,Padding=new Padding(0,0,0,8)};
 var choose=new Button{Text="设置临时目录",Width=135,Dock=DockStyle.Right};
 var open=new Button{Text="打开目录",Width=106,Dock=DockStyle.Right};
 choose.Click+=(s,e)=>ChooseFolder();
 open.Click+=(s,e)=>{try{Directory.CreateDirectory(folder);System.Diagnostics.Process.Start("explorer.exe","\""+folder+"\"");}catch(Exception ex){MessageBox.Show(ex.Message);}};
 row.Controls.AddRange(new Control[]{location,choose,open});
 try{if(File.Exists(config)){var f=File.ReadAllText(config);if(Path.IsPathRooted(f))folder=f;}}catch(Exception ex){MessageBox.Show(ex.Message);}
 ShowFolder();
 FormClosing+=(s,e)=>{if(copying){e.Cancel=true;return;}
 lock(queue){if(warning!=""&&!SaveState()){e.Cancel=true;RefreshQueue();return;}
 pin=null;owner="";}};
 
 Controls.AddRange(new Control[]{list,side,status,row,bar,title});
 DragEnter+=(s,e)=>e.Effect=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;
 DragDrop+=(s,e)=>AddFiles((string[])e.Data.GetData(DataFormats.FileDrop));
 Restore();
 var order=new CheckBox{Text="按队列改写发送副本的拍摄时间（JPG、PNG、MP4、MOV、M4V）",Dock=DockStyle.Top,Height=36,Checked=ordered,ForeColor=Color.Teal};
 Controls.Add(order);Controls.SetChildIndex(order,2); // Reserve space above the list before DockStyle.Fill runs.
 order.CheckedChanged+=(s,e)=>{lock(queue){ordered=order.Checked;foreach(var item in queue)item.stamp=0;SaveState();}RefreshQueue();};
 AddFiles(args);reset();
 Shown+=(s,e)=>{
 new Thread(()=>{while(true){try{var c=server.AcceptTcpClient();ThreadPool.QueueUserWorkItem(_=>Serve(c));}catch(SocketException){Thread.Sleep(300);}}}){IsBackground=true}.Start();};
 }
 public static void Assign(Item[] images,long previous,long now){
 const long sec=TimeSpan.TicksPerSecond;
 long cursor=Math.Max(previous,now-now%sec-images.Length*sec);
 foreach(var x in images){if(x.stamp==0)x.stamp=cursor+sec;else if(x.stamp<=previous)x.stamp=previous+sec;previous=x.stamp;cursor=x.stamp;}
 }
 static void Reply(Stream s,int code,string body,Stream file=null,string mime="application/octet-stream",VideoDates video=null){
 var bytes=Encoding.UTF8.GetBytes(body);
 var h=Encoding.ASCII.GetBytes("HTTP/1.1 "+code+" "+(code==200?"OK":"Error")+"\r\nConnection: close\r\nCache-Control: no-store\r\nContent-Type: "+(file==null?"application/json":mime)+"\r\nContent-Length: "+(file==null?bytes.Length:file.Length)+"\r\n\r\n");
 s.Write(h,0,h.Length);if(video!=null)video.Send(s);else if(file!=null)file.CopyTo(s);else s.Write(bytes,0,bytes.Length);
 }
 void Serve(TcpClient c){
 using(c)try{
 c.NoDelay=true;c.ReceiveTimeout=5000;c.SendTimeout=30000;
 var s=c.GetStream();var buf=new StringBuilder();
 while(buf.Length<8192){int x=s.ReadByte();if(x<0)return;buf.Append((char)x);if(x==10&&buf.ToString().EndsWith("\r\n\r\n"))break;}
 var lines=buf.ToString().Split(new[]{"\r\n"},StringSplitOptions.None);
 var req=lines[0].Split(' ');if(req[0]=="POST"){
 if(lines.Any(l=>l.StartsWith("Expect: 100-continue",StringComparison.OrdinalIgnoreCase))){
 var interim=Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");s.Write(interim,0,interim.Length);}
 foreach(string line in lines)if(line.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase)){
 int n;if(!int.TryParse(line.Substring(15).Trim(),out n)||n<0||n>4096)return;
 for(int i=0;i<n;i++)if(s.ReadByte()<0)return;
 }}
 string client=((IPEndPoint)c.Client.RemoteEndPoint).Address.ToString();
 string prefix="http://"+((IPEndPoint)c.Client.LocalEndPoint).Address+":"+port+"/";
 long stamp=0;bool manifest;string[] urls=null;
 bool changed=false;int code=200;string result="[]",path=null,requested="";
 lock(queue){
 manifest=pin!=null&&req[0]=="GET"&&req[1]=="/"+pin;
 var t=queue.Count>0?queue.Peek():null;
 if(manifest&&owner==""){owner=client;changed=true;}
 if(owner!=client)code=403;
 else if(manifest){
 if(ordered){
 var images=queue.Where(x=>Regex.IsMatch(x.path,@"\.(jpe?g|png|mp4|mov|m4v)$",RegexOptions.IgnoreCase)).ToArray();
 Assign(images,last,DateTime.Now.Ticks);
 SaveState();}
 urls=queue.Select(v=>prefix+v.id+Path.GetExtension(v.path).ToLowerInvariant()).ToArray();}
 else if(t!=null&&req[1]=="/"+t.id+Path.GetExtension(t.path).ToLowerInvariant()){
 if(req[0]=="GET"){stamp=t.stamp;path=t.path;requested=t.id;}
 else if(req[0]=="POST"&&sent==t.id){long prior=last;last=Math.Max(last,t.stamp);queue.Dequeue();done++;changed=true;
 if(SaveState()){sent="";result="{}";}
 else{var rest=queue.ToArray();queue.Clear();queue.Enqueue(t);foreach(var v in rest)queue.Enqueue(v);last=prior;done--;code=503;}}
 else code=409;
 }else code=409;
 }
 if(changed)BeginInvoke(new Action(RefreshQueue));
 if(urls!=null)result=Json().Serialize(urls);
 if(path==null)Reply(s,code,result);
 else {FileStream f;try{f=File.OpenRead(path);}catch{Reply(s,410,"{}");return;}string ext=Path.GetExtension(path).Substring(1).ToLowerInvariant();
 if(ext=="jpg")ext="jpeg";if(ext=="tif")ext="tiff";
 using(f){if(f.Length==0){Reply(s,410,"[]");return;}
 string mime=ext=="mov"?"video/quicktime":(ext=="mp4"||ext=="m4v")?"video/mp4":"image/"+ext;
 if(stamp==0)Reply(s,200,"",f,mime);
 else if(mime.StartsWith("video/")){
 VideoDates video;
 try{video=new VideoDates(f,stamp);}
 catch(Exception){BeginInvoke(new Action(()=>{status.Text="无法改写视频时间，请取消勾选后重扫或移除："+Path.GetFileName(path);}));return;}
 Reply(s,200,"",f,mime,video);}
 else {
 Stream copy;
 try{using(var reader=new BinaryReader(f))copy=new Album().ConvertFile(reader.ReadBytes(checked((int)f.Length)),stamp);}
 catch(Exception){BeginInvoke(new Action(()=>{status.Text="无法写入拍摄时间，请取消勾选后重扫或移除此文件："+Path.GetFileName(path);}));return;}
 using(copy)Reply(s,200,"",copy,mime);}
 lock(queue){if(queue.Count>0&&queue.Peek().id==requested)sent=requested;}
 }}
 }catch(Exception){}
 }
 [STAThread]static void Main(string[] args){Application.EnableVisualStyles();bool first;
 using(var guard=new Mutex(true,@"Local\ShunChuanPasteQueueV2",out first)){
 if(!first){MessageBox.Show("顺传已打开，请在原窗口添加文件。");return;}
 try{Application.Run(new Sender(args));}catch(Exception ex){MessageBox.Show("无法打开顺传，已保留队列文件。"+ex.Message);}}}
}
