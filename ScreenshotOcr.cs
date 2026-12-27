using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows.Forms;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage;
using Windows.Storage.Streams;

internal static class QingjianOcr {
  static Task<T> ToTask<T>(object op) {
    var type=Type.GetType("System.WindowsRuntimeSystemExtensions, System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089",true);
    var method=type.GetMethods().First(m=>m.Name=="AsTask"&&m.IsGenericMethodDefinition&&m.GetGenericArguments().Length==1&&m.GetParameters().Length==1&&m.GetParameters()[0].ParameterType.Name=="IAsyncOperation`1");
    return (Task<T>)method.MakeGenericMethod(typeof(T)).Invoke(null,new[]{op});
  }
  internal static async Task<List<string>> Recognize(string path) {
    var info=new FileInfo(path);
    if(!info.Exists || info.Length>25L*1024*1024) throw new Exception("图片不存在或大于 25 MB。");
    if(!new[]{".png",".jpg",".jpeg",".bmp",".tif",".tiff"}.Contains(info.Extension.ToLowerInvariant())) throw new Exception("仅支持 PNG/JPG/BMP/TIFF 图片。");
    var engine=OcrEngine.TryCreateFromLanguage(new Language("zh-Hans-CN")) ?? OcrEngine.TryCreateFromUserProfileLanguages();
    if(engine==null) throw new Exception("Windows 未安装 OCR 识别语言，请在系统语言设置添加所需语言。");
    StorageFile file=await ToTask<StorageFile>(StorageFile.GetFileFromPathAsync(info.FullName));
    using(IRandomAccessStream stream=await ToTask<IRandomAccessStream>(file.OpenAsync(FileAccessMode.Read))) {
      var decoder=await ToTask<BitmapDecoder>(BitmapDecoder.CreateAsync(stream));
      if(decoder.PixelWidth==0 || decoder.PixelHeight==0 || (long)decoder.PixelWidth*decoder.PixelHeight>45000000)throw new Exception("图片尺寸过大或无效，请裁切为通讯录名称区域。");
      uint max=OcrEngine.MaxImageDimension;
      double scale=Math.Min(1.0,Math.Min(max/(double)decoder.PixelWidth,max/(double)decoder.PixelHeight));
      var transform=new BitmapTransform(){ScaledWidth=(uint)Math.Max(1,Math.Floor(decoder.PixelWidth*scale)),ScaledHeight=(uint)Math.Max(1,Math.Floor(decoder.PixelHeight*scale))};
      using(SoftwareBitmap bmp=await ToTask<SoftwareBitmap>(decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Premultiplied,transform,ExifOrientationMode.RespectExifOrientation,ColorManagementMode.DoNotColorManage))) {
        var result=await ToTask<OcrResult>(engine.RecognizeAsync(bmp));
        return result.Lines.Select(line=>Regex.Replace(line.Text.Trim(), @"(?<=[\u3400-\u9fff])\s+(?=[\u3400-\u9fff])", "")).Where(line=>line.Length>0).ToList();
      }
    }
  }
  static async Task<int> SelfTest(){
    string name=Path.Combine(Path.GetTempPath(),"Qingjian-selftest-"+Guid.NewGuid().ToString("N")+".png");
    try{
      using(var bmp=new Bitmap(980,380))
      using(var g=Graphics.FromImage(bmp))
      using(var font=new Font("Microsoft YaHei",42,FontStyle.Regular,GraphicsUnit.Pixel)){
        g.Clear(Color.White);g.DrawString("测试福利群",font,Brushes.Black,40,35);g.DrawString("虚构购物好友",font,Brushes.Black,40,145);g.DrawString("SAMPLE CONTACT",font,Brushes.Black,40,255);bmp.Save(name,System.Drawing.Imaging.ImageFormat.Png);
      }
      var lines=await Recognize(name);
      var output=String.Join("\n",lines);
      string clean=output.Replace(" ","");
      if(!clean.Contains("测试福利群")||!clean.Contains("虚构购物好友"))throw new Exception("中文 OCR 自检失败："+output);
      File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ocr-selftest-result.txt"),"PASS\r\n"+output,new UTF8Encoding(false));
      return 0;
    }finally{if(File.Exists(name))File.Delete(name);}
  }
  [STAThread] static int Main(string[] args){
    if(args.Length==1&&args[0]=="--self-test"){
      try{return SelfTest().GetAwaiter().GetResult();}catch(Exception e){File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ocr-selftest-result.txt"),"FAIL "+e.Message,new UTF8Encoding(false));return 1;}
    }
    Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new OCRWindow());return 0;
  }
}

internal sealed class OCRWindow:Form {
  private readonly CheckedListBox candidates=new CheckedListBox();
  private readonly Label status=new Label();
  private readonly Button choose=new Button(),copy=new Button(),save=new Button(),open=new Button(),all=new Button(),none=new Button(),clear=new Button();
  private readonly HashSet<string> seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  private bool busy;
  public OCRWindow(){
    Text="清简 · 截图识别 v1.1";Width=680;Height=680;MinimumSize=new Size(480,420);StartPosition=FormStartPosition.CenterScreen;Font=new Font("Microsoft YaHei UI",10);BackColor=Color.FromArgb(245,245,247);AllowDrop=true;
    var heading=new Label(){Text="批量识别通讯录截图",Font=new Font("Microsoft YaHei UI",18,FontStyle.Bold),AutoSize=true,ForeColor=Color.FromArgb(29,29,31)};
    var hint=new Label(){Text="仅选取你自己提供的通讯录 / 群聊名称区域截图。不读取微信或自动截屏。OCR 可能读错，请勾选核实后的名称。图片在本机识别，不联网。",AutoSize=true,MaximumSize=new Size(600,0),ForeColor=Color.FromArgb(100,100,105)};
    choose.Text="选择截图（多选）";copy.Text="复制选中名称";save.Text="保存 TXT";open.Text="打开清理工作台";all.Text="全选";none.Text="全不选";clear.Text="清空结果";
    var panel=new TableLayoutPanel(){Dock=DockStyle.Fill,Padding=new Padding(20),ColumnCount=1,RowCount=7};panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
    panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
    var top=Flow(choose,open);var bottom=Flow(all,none,clear);var actions=Flow(copy,save);
    candidates.Dock=DockStyle.Fill;candidates.CheckOnClick=true;candidates.HorizontalScrollbar=true;candidates.IntegralHeight=false;candidates.AllowDrop=true;candidates.BackColor=Color.White;
    status.AutoSize=true;status.ForeColor=Color.FromArgb(0,113,227);status.Text="可选择或拖入最多 20 张截图。";
    panel.Controls.Add(heading,0,0);panel.Controls.Add(hint,0,1);panel.Controls.Add(top,0,2);panel.Controls.Add(candidates,0,3);panel.Controls.Add(bottom,0,4);panel.Controls.Add(actions,0,5);panel.Controls.Add(status,0,6);Controls.Add(panel);
    choose.Click+=async(s,e)=>{using(var d=new OpenFileDialog(){Filter="图片|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff",Multiselect=true,CheckFileExists=true})if(d.ShowDialog()==DialogResult.OK)await Import(d.FileNames);};
    open.Click+=(s,e)=>{try{Process.Start(new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"index.html")){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(ex.Message,"打开失败");}};
    all.Click+=(s,e)=>{for(int i=0;i<candidates.Items.Count;i++)candidates.SetItemChecked(i,true);};none.Click+=(s,e)=>{for(int i=0;i<candidates.Items.Count;i++)candidates.SetItemChecked(i,false);};clear.Click+=(s,e)=>{if(MessageBox.Show("仅清空本次本地识别结果？","清简",MessageBoxButtons.OKCancel)==DialogResult.OK){candidates.Items.Clear();seen.Clear();status.Text="本次识别结果已清空。";}};
    copy.Click+=(s,e)=>{string text=SelectedText();if(text.Length==0){status.Text="请勾选已核对的名称。";return;}try{Clipboard.SetText(text);status.Text="已复制，请打开工作台点击「读取剪贴板」或粘贴。";}catch(Exception ex){status.Text=ex.Message;}};
    save.Click+=(s,e)=>{string text=SelectedText();if(text.Length==0){status.Text="请先勾选名称。";return;}using(var d=new SaveFileDialog(){Filter="UTF-8 文本|*.txt",FileName="清简识别候选.txt",OverwritePrompt=true})if(d.ShowDialog()==DialogResult.OK){try{File.WriteAllText(d.FileName,text,new UTF8Encoding(true));status.Text="已保存，请在工作台导入 TXT。";}catch(Exception ex){status.Text=ex.Message;}}};
    DragEnter+=DragIn;candidates.DragEnter+=DragIn;DragDrop+=DragFiles;candidates.DragDrop+=DragFiles;
    candidates.ItemCheck+=(s,e)=>{BeginInvoke(new Action(()=>{if(!busy)status.Text=String.Format("已识别 {0} 行，已选 {1} 行。",candidates.Items.Count,candidates.CheckedItems.Count);}));};
  }
  private static FlowLayoutPanel Flow(params Button[] controls){var p=new FlowLayoutPanel(){AutoSize=true,Dock=DockStyle.Fill,WrapContents=true};foreach(var b in controls){b.AutoSize=true;b.FlatStyle=FlatStyle.Flat;b.Padding=new Padding(5);b.Margin=new Padding(0,6,8,4);p.Controls.Add(b);}return p;}
  private string SelectedText(){return String.Join(Environment.NewLine,candidates.CheckedItems.Cast<object>().Select(x=>x.ToString()));}
  private void DragIn(object sender,DragEventArgs e){if(!busy&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;}
  private async void DragFiles(object sender,DragEventArgs e){if(!busy&&e.Data.GetDataPresent(DataFormats.FileDrop))await Import((string[])e.Data.GetData(DataFormats.FileDrop));}
  private async Task Import(string[] paths){
    if(busy)return;if(paths==null||paths.Length==0)return;if(paths.Length>20){status.Text="每次最多 20 张截图。";return;}
    busy=true;choose.Enabled=false;clear.Enabled=false;copy.Enabled=false;save.Enabled=false;all.Enabled=false;none.Enabled=false;
    int ok=0,errors=0,added=0;
    try{
      foreach(string f in paths){
        status.Text=String.Format("本地识别 {0}/{1}…",ok+errors+1,paths.Length);
        try{var lines=await QingjianOcr.Recognize(f);foreach(string line in lines){if(line.Length>200||!seen.Add(line))continue;candidates.Items.Add(line,false);added++;}ok++;}
        catch(Exception ex){errors++;MessageBox.Show(Path.GetFileName(f)+"："+ex.Message,"识别失败",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
      }
      status.Text=String.Format("识别完成：{0} 张成功、{1} 张失败，新增 {2} 行。请人工勾选。",ok,errors,added);
    }finally{busy=false;choose.Enabled=true;clear.Enabled=true;copy.Enabled=true;save.Enabled=true;all.Enabled=true;none.Enabled=true;}
  }
}
