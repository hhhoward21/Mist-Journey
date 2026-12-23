// One XYZ swept sample box per walking reference. Intersections include fully contained triangles.
// Grid-based broad phase only. Exact triangle/AABB SAT tests are in double precision.
#include <algorithm>
#include <cmath>
#include <vector>
#include <unordered_map>
using namespace std;
struct P {
 double x,y,z;
 P operator-(P r)const{return {x-r.x,y-r.y,z-r.z};}
 double dot(P r)const{return x*r.x+y*r.y+z*r.z;}
 P cross(P r)const{return {y*r.z-z*r.y,z*r.x-x*r.z,x*r.y-y*r.x};}
};
struct Box{P c,h;};
static vector<Box> boxes;
static unordered_map<int,vector<int>> cells;
static int cell(double u){return int(floor(u*.5));}
static int hashxy(int x,int y){return 8192*x+y;}
extern "C" void start(int n,const double* c){
 boxes.clear();cells.clear();
 for(int i=0;i<n;++i,c+=6){
  boxes.push_back({{c[0],c[1],c[2]},{c[3],c[4],c[5]}});
  cells[hashxy(cell(c[0]),cell(c[1]))].push_back(i);
 }
}
static bool sat(P a,P b,P c,P h){
 auto separate=[&](P q){
  double r=abs(q.x)*h.x+abs(q.y)*h.y+abs(q.z)*h.z;
  double u=q.dot(a),v=q.dot(b),w=q.dot(c);
  return min({u,v,w})>r || max({u,v,w})< -r;
 };
 if(separate((b-a).cross(c-a)))return false;
 for(auto d:{b-a,c-b,a-c})if(separate({0,d.z,-d.y})||separate({-d.z,0,d.x})||separate({d.y,-d.x,0}))return false;
 return true;
}
extern "C" int test(int nv,const float*v,int nt,const int*t,const double*w,int*ans){
 vector<P> p(nv);
 for(auto &s:p){
 auto dot=[&](int a){return w[a]*v[0]+w[a+1]*v[1]+w[a+2]*v[2]+w[a+3];};s={dot(0),dot(4),dot(8)};v+=3;}
 int count=0;
 for(int j=0;j<nt;++j,t+=3){
  auto a=p[t[0]],b=p[t[1]],c=p[t[2]];
  double l=min({a.x,b.x,c.x}),r=max({a.x,b.x,c.x}),f=min({a.y,b.y,c.y}),g=max({a.y,b.y,c.y}),e=min({a.z,b.z,c.z}),u=max({a.z,b.z,c.z});
  for(int x=cell(l-.37);x<=cell(r+.37);++x)for(int y=cell(f-.37);y<=cell(g+.37);++y){
   auto it=cells.find(hashxy(x,y));if(it==cells.end())continue;
   for(int k:it->second){
    if(ans[k])continue;
    auto h=boxes[k].h,o=boxes[k].c;
    if(l>o.x+h.x||r<o.x-h.x||f>o.y+h.y||g<o.y-h.y||e>o.z+h.z||u<o.z-h.z)continue;
    if(sat(a-o,b-o,c-o,h)){ans[k]=j+1;++count;}
   }
  }
 }
 return count;
}
extern "C" void support(int nv,const float*v,int nt,const int*t,const double*w,double*ans){
 vector<P> p(nv);
 for(auto &s:p){
 auto dot=[&](int a){return w[a]*v[0]+w[a+1]*v[1]+w[a+2]*v[2]+w[a+3];};s={dot(0),dot(4),dot(8)};v+=3;}
 for(int j=0;j<nt;++j,t+=3){
  auto a=p[t[0]],b=p[t[1]],c=p[t[2]],u=b-a,r=c-a,h=u.cross(r);
  if(abs(h.z)<1e-12 || h.z*h.z<.09*h.dot(h))continue;
  for(int x=cell(min({a.x,b.x,c.x}));x<=cell(max({a.x,b.x,c.x}));++x)
  for(int y=cell(min({a.y,b.y,c.y}));y<=cell(max({a.y,b.y,c.y}));++y){
    auto it=cells.find(hashxy(x,y));if(it==cells.end())continue;
    for(int k:it->second){
      auto o=boxes[k].c,d=o-a;double s=(d.x*r.y-d.y*r.x)/h.z,q=(u.x*d.y-u.y*d.x)/h.z;
      // Metric tolerance at a material or tile boundary, 5 micrometres.
      double t=5e-6/abs(h.z);
      if(s < -t*hypot(r.x,r.y) || q < -t*hypot(u.x,u.y) || s+q>1+t*hypot(r.x-u.x,r.y-u.y))continue;
      double z=a.z+s*u.z+q*r.z;if(z<=o.z+.1425 && z>=o.z-2.3575)ans[k]=max(ans[k],z);
    }
  }
 }
}
