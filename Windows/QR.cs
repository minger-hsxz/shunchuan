using System;
using System.Drawing;
using System.Collections.Generic;
using System.Text;
class QR {
 static int Mul(int x,int y){int z=0;while(y>0){if((y&1)!=0)z^=x;x<<=1;if(x>=256)x^=285;y>>=1;}return z;}
 public static Bitmap Make(string url){
 // QR version 3, level L, mask 0
 var data=new List<int>();int last=4;
 var bytes=Encoding.ASCII.GetBytes(url);
 if(bytes.Length>53)throw new ArgumentException();
 foreach(int n in new[]{bytes.Length}){data.Add(last*16+n/16);last=n%16;}
 foreach(int n in bytes){data.Add(last*16+n/16);last=n%16;}
 data.Add(last*16);bool alt=false;while(data.Count<55){data.Add(alt?17:236);alt=!alt;}
 int[] g=new int[16];g[0]=1;int root=1;
 for(int i=0;i<15;i++){for(int j=i+1;j>0;j--)g[j]^=Mul(g[j-1],root);root=Mul(root,2);}
 int[] r=new int[70];data.CopyTo(r);
 for(int i=0;i<55;i++){int f=r[i];for(int j=0;j<=15;j++)r[i+j]^=Mul(f,g[j]);}
 data.CopyTo(r);
 int[,] m=new int[29,29];
 Action<int,int,bool> set=(x,y,dark)=>{if(x>=0&&x<29&&y>=0&&y<29)m[x,y]=dark?1:-1;};
 for(int i=0;i<29;i++){set(i,6,i%2==0);set(6,i,i%2==0);}
 foreach(int a in new[]{3,25})foreach(int b in new[]{3,25})if(a+b!=50)
 for(int x=-4;x<=4;x++)for(int y=-4;y<=4;y++){int d=Math.Max(Math.Abs(x),Math.Abs(y));set(a+x,b+y,d!=2&&d!=4);}
 for(int x=-2;x<=2;x++)for(int y=-2;y<=2;y++)set(22+x,22+y,Math.Max(Math.Abs(x),Math.Abs(y))!=1);
 for(int i=0;i<15;i++){
 bool bit=((0x77c4>>i)&1)!=0;
 if(i<8)set(8,i<6?i:i+1,bit);else set(i==8?7:14-i,8,bit);
 if(i<8)set(28-i,8,bit);else set(8,14+i,bit);
 }
 set(8,21,true);
 int k=0;bool up=true;
 for(int col=28;col>0;col-=2){if(col==6)col--;for(int h=0;h<29;h++)for(int x=col;x>=col-1;x--){
 int y=up?28-h:h;if(m[x,y]!=0)continue;
 bool bit=k<560&&((r[k/8]>>(7-k%8))&1)!=0;set(x,y,bit^((x+y)%2==0));k++;
 }up=!up;}
 Bitmap img=new Bitmap(222,222);
 using(var gr=Graphics.FromImage(img)){gr.Clear(Color.White);for(int x=0;x<29;x++)for(int y=0;y<29;y++)if(m[x,y]==1)gr.FillRectangle(Brushes.Black,24+x*6,24+y*6,6,6);}
 return img;
 }
}
