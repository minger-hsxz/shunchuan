using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Globalization;

// Replace fixed-width fields while streaming. Keep all media offsets unchanged.
sealed class VideoDates {
 readonly Stream source;
 readonly SortedDictionary<long,byte[]> edits=new SortedDictionary<long,byte[]>();
 readonly DateTimeOffset when;
 readonly long seconds;
 bool movie;
 struct Box { public long start,end; public string type; }
 byte[] Bytes(long pos,int len){
  source.Position=pos;
  var a=new byte[len];
  for(int n=0;n<len;){int r=source.Read(a,n,len-n);if(r==0)throw new EndOfStreamException();n+=r;}
  return a;
 }
 long Number(long pos,int count){
  long n=0;foreach(byte c in Bytes(pos,count))n=checked(n*256+c);return n;
 }
 IEnumerable<Box> Boxes(long p,long end){
  while(end-p>=8){
   long size=Number(p,4),header=8;
   string type=Encoding.GetEncoding(28591).GetString(Bytes(p+4,4));
   if(size==1){size=Number(p+8,8);header=16;}
   else if(size==0)size=end-p;
   if(size<header||size>end-p)throw new InvalidDataException();
   yield return new Box{type=type,start=p+header,end=p+size};
   p+=size;
  }
 }
 void Header(Box box){
  int version=Bytes(box.start,1)[0],width=version==1?8:4;
  if(version>1||box.end-box.start<4+width*2||seconds<0||(width==4&&seconds>uint.MaxValue))throw new InvalidDataException();
  var value=new byte[width];long n=seconds;
  for(int i=width-1;i>=0;i--){value[i]=(byte)n;n>>=8;}
  edits[box.start+4]=value;edits[box.start+4+width]=value;
  if(box.type=="mvhd")movie=true;
 }
 void DateText(long start,long end){
  long length=end-start;
  if(length<19||length>256)return;
  string fmt=length>=25?"yyyy-MM-dd'T'HH:mm:sszzz":"yyyy-MM-dd'T'HH:mm:ss";
  string text=when.ToString(fmt,CultureInfo.InvariantCulture);
  if(length==24)text+=when.ToString("zzz",CultureInfo.InvariantCulture).Replace(":","");
  else if(length>=20&&length<24)text=when.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture);
  edits[start]=Encoding.ASCII.GetBytes(text.PadRight((int)length,'\0'));
 }
 void Meta(Box meta){
  long p=meta.start;if(meta.end-p<8)return;
  if(Number(p,4)<8)p+=4;
  var keys=new HashSet<string>();keys.Add("\u00a9day");
  foreach(var box in Boxes(p,meta.end)){
   if(box.type!="keys"||box.end-box.start<8)continue;
   int i=0;
   foreach(var key in Boxes(box.start+8,box.end)){
    i++;
    if(key.end-key.start==32 && Encoding.UTF8.GetString(Bytes(key.start,32))=="com.apple.quicktime.creationdate")
     keys.Add(new string(new[]{(char)(i>>24),(char)((i>>16)&255),(char)((i>>8)&255),(char)(i&255)}));
   }
  }
  foreach(var box in Boxes(p,meta.end))if(box.type=="ilst")
   foreach(var entry in Boxes(box.start,box.end))if(keys.Contains(entry.type))
    foreach(var data in Boxes(entry.start,entry.end))if(data.type=="data"&&data.end-data.start>=8&&Number(data.start,4)==1)
     DateText(data.start+8,data.end);
 }
 void Visit(long start,long end,string parent){
  foreach(var box in Boxes(start,end)){
   string t=box.type;
   if(parent=="root"){if(t=="moov")Visit(box.start,box.end,t);continue;}
   if((parent=="moov"&&t=="trak")||(parent=="trak"&&t=="mdia")||(parent!="udta"&&t=="udta"))Visit(box.start,box.end,t);
   else if(t=="mvhd"||t=="tkhd"||t=="mdhd")Header(box);
   else if(t=="meta")Meta(box);
   else if(parent=="udta"&&t=="\u00a9day"&&box.end-box.start>=4){
    long len=Number(box.start,2);if(len<=box.end-box.start-4)DateText(box.start+4,box.start+4+len);
   }
  }
 }
 public VideoDates(Stream input,long ticks){
  source=input;when=new DateTimeOffset(new DateTime(ticks,DateTimeKind.Local));
  seconds=(when.UtcTicks-new DateTime(1904,1,1).Ticks)/TimeSpan.TicksPerSecond;
  Visit(0,input.Length,"root");if(!movie)throw new InvalidDataException();input.Position=0;
 }
 public void Send(Stream output){
  byte[] buf=new byte[131072];
  foreach(var edit in edits){
   while(source.Position<edit.Key){
    int n=source.Read(buf,0,(int)Math.Min(buf.Length,edit.Key-source.Position));
    if(n==0)throw new EndOfStreamException();output.Write(buf,0,n);
   }
   output.Write(edit.Value,0,edit.Value.Length);source.Position=edit.Key+edit.Value.Length;
  }
  source.CopyTo(output);
 }
}
