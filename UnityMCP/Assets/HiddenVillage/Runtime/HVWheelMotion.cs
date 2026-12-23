using System;
using UnityEngine;
namespace HiddenVillage {
 // E1 contains the evaluated meshes at frame 1. Apply the change from frame 1
 // in Unity metres. Both visible LODs and the collision meshes share each axle.
 internal static class HVWheelMotion {
  public static Vector3 Pivot(string source)=>source=="O1108"?
   new Vector3(-148,5.912211f,-457):new Vector3(-677.697876f,6.781014f,286.832184f);
  public static Quaternion Rotation(string source,double seconds){
   bool clock=source=="O1108";
   var axis=clock?Vector3.back:new Vector3(-.821156f,0,.570704f);
   double radians=seconds*24*(clock?.01291666667:.01090830782);
   return Quaternion.AngleAxis((float)(radians%(2*Math.PI))*Mathf.Rad2Deg,axis);
  }
  public static Matrix4x4 Motion(string source,double seconds){
   if(source=="O1057"||source=="O1435"){
    bool clock=source=="O1057";
    double rate=clock?.31:.3054326191;
    double Height(double frame)=>.61+.52*Math.Sin(frame*rate);
    float scale=(float)(Height(1+seconds*24)/Height(1));
    var m=Matrix4x4.identity;m.m11=scale;m.m13=(1-scale)*(clock?3.716f:.931014f);return m;
   }
   var p=Pivot(source);
   return Matrix4x4.TRS(p,Rotation(source,seconds),Vector3.one)*Matrix4x4.Translate(-p);
  }
 }
}
