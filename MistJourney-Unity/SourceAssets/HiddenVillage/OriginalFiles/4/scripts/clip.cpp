#include <algorithm>
#include <cmath>
#include <cstring>
struct Point {double v[5];};
static inline Point intersection(Point a,Point b,int dim,double cut){
 if(a.v[dim]>b.v[dim])std::swap(a,b);
 double t=(cut-a.v[dim])/(b.v[dim]-a.v[dim]);Point r;
 for(int i=0;i<5;i++)r.v[i]=a.v[i]+t*(b.v[i]-a.v[i]);r.v[dim]=cut;return r;
}
extern "C" long clip(const double *xyz,long n,double *out,long cap){
 long r=0;
 for(long k=0;k<n;k++,xyz+=9){
  Point base[3];int mn[2]={999999,999999},mx[2]={-999999,-999999};
  for(int j=0;j<3;j++){
   for(int d=0;d<3;d++){double val=base[j].v[d]=xyz[3*j+d];if(d<2){int i=floor(val/128);mn[d]=std::min(mn[d],i);mx[d]=std::max(mx[d],i);}}
   base[j].v[3]=(j==1);base[j].v[4]=(j==2);
  }
  for(int x=mn[0];x<=mx[0];x++)for(int y=mn[1];y<=mx[1];y++){
   Point a[16],z[16];memcpy(a,base,3*sizeof(Point));int m=3;
   for(int u=0;u<4&&m>=3;u++){
    int d=u/2,upper=u%2;double lim=((d==0?x:y)+upper)*128.;int t=0;
    for(int j=0;j<m;j++){
     Point p=a[j],q=a[(j+1)%m];double s=(p.v[d]-lim)*(upper?-1:1),e=(q.v[d]-lim)*(upper?-1:1);
     if(s>=0)z[t++]=p;
     if((s<0&&e>0)||(s>0&&e<0))z[t++]=intersection(p,q,d,lim);
    }memcpy(a,z,t*sizeof(Point));m=t;
   }
   for(int j=1;j<m-1;j++){
    double det=(a[j].v[3]-a[0].v[3])*(a[j+1].v[4]-a[0].v[4])-(a[j].v[4]-a[0].v[4])*(a[j+1].v[3]-a[0].v[3]);
    if(det<=1e-16)continue;
    if(r>=cap)return -1;
    double *p=out+18*r++;p[0]=k;p[1]=x;p[2]=y;
    memcpy(p+3,a,40);memcpy(p+8,a+j,40);memcpy(p+13,a+j+1,40);
   }
  }
 }return r;
}
