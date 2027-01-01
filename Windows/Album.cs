using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
class Album {
 byte[] b; bool le;
 int Read(int p,int n){int x=0;for(int i=0;i<n;i++)x=checked(x*256+b[p+(le?n-1-i:i)]);return x;}
 void Put(byte[] a,int p,int n,int x){for(int i=0;i<n;i++){a[p+(le?i:n-1-i)]=(byte)x;x>>=8;}}
 SortedDictionary<int,byte[]> Dir(int p,out int next){
 var d=new SortedDictionary<int,byte[]>(); next=0;if(p==0)return d;
 int count=Read(p,2);p+=2;
 for(int i=0;i<count;i++,p+=12){var v=new byte[12];Buffer.BlockCopy(b,p,v,0,12);d[Read(p,2)]=v;}
 next=Read(p,4);return d;}
 byte[] Entry(int tag,int pos){var a=new byte[12];Put(a,0,2,tag);Put(a,2,2,tag==34665?4:2);Put(a,4,4,tag==34665?1:20);Put(a,8,4,pos);return a;}
 int WriteDir(MemoryStream s,SortedDictionary<int,byte[]> d,int next){
 int p=(int)s.Position;var a=new byte[4];Put(a,0,2,d.Count);s.Write(a,0,2);foreach(var v in d.Values)s.Write(v,0,12);Put(a,0,4,next);s.Write(a,0,4);return p;}
 byte[] Stamp(byte[] old,long ticks){
 b=old??new byte[]{73,73,42,0,0,0,0,0};le=b[0]==73;
 if(b[0]!=b[1]||(!le&&b[0]!=77)||Read(2,2)!=42)throw new InvalidDataException();
 int next,n;var root=Dir(Read(4,4),out next);
 int sub=0;if(root.ContainsKey(34665)){var tmp=b;b=root[34665];sub=Read(8,4);b=tmp;}
 var ex=Dir(sub,out n);
 var s=new MemoryStream();s.Write(b,0,b.Length);if(b.Length%2!=0)s.WriteByte(0);
 int p=(int)s.Position;
 var date=Encoding.ASCII.GetBytes(new DateTime(ticks).ToString("yyyy:MM:dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture)+"\0");s.Write(date,0,20);
 foreach(int k in new[]{36880,36881,36882,37520,37521,37522})ex.Remove(k);
 ex[36867]=Entry(36867,p);ex[36868]=Entry(36868,p);root[306]=Entry(306,p);
 root[34665]=Entry(34665,WriteDir(s,ex,n));int first=WriteDir(s,root,next);
 var r=s.ToArray();Put(r,4,4,first);return r;}
 static readonly uint[] table=Enumerable.Range(0,256).Select(i=>{uint c=(uint)i;for(int j=0;j<8;j++)c=(c>>1)^((c&1)==1?0xedb88320u:0u);return c;}).ToArray();
 public Stream ConvertFile(byte[] data,long ticks){
 b=data;le=false;bool png=data[0]==137&&data[1]==80;
 if(!png&&Read(0,2)!=0xffd8)throw new InvalidDataException();
 int insert=png?33:2,start=-1,end=-1;byte[] old=null;
 for(int i=insert;i<data.Length;){
 int size,head;bool found;
 if(png){size=checked(Read(i,4)+12);head=8;string type=Encoding.ASCII.GetString(data,i+4,4);found=type=="eXIf";if(type=="IEND")break;}
 else{if(data[i]!=255||data[i+1]==218||data[i+1]==217)break;
 size=Read(i+2,2)+2;head=10;if(data[i+1]==224&&i==2)insert=i+size;
 found=data[i+1]==225&&size>=10&&Encoding.ASCII.GetString(data,i+4,6)=="Exif\0\0";}
 if(found){start=i;end=checked(i+size);old=new byte[size-head-(png?4:0)];Buffer.BlockCopy(data,i+head,old,0,old.Length);break;}
 i=checked(i+size);}
 var e=Stamp(old,ticks);le=false;
 var a=new byte[e.Length+(png?12:10)];
 if(png){Put(a,0,4,e.Length);Encoding.ASCII.GetBytes("eXIf").CopyTo(a,4);e.CopyTo(a,8);uint crc=uint.MaxValue;for(int i=4;i<a.Length-4;i++)crc=table[(crc^a[i])&255]^(crc>>8);Put(a,a.Length-4,4,(int)~crc);}
 else{if(a.Length>65537)throw new InvalidDataException();a[0]=255;a[1]=225;Put(a,2,2,a.Length-2);Encoding.ASCII.GetBytes("Exif").CopyTo(a,4);e.CopyTo(a,10);}
 var s=new MemoryStream(data.Length+a.Length);s.Write(data,0,insert);s.Write(a,0,a.Length);
 if(start>=0){s.Write(data,insert,start-insert);insert=end;}
 s.Write(data,insert,data.Length-insert);s.Position=0;return s;}
}
