Shader "Parcel/Sky" {
 Properties { _Daylight ("Daylight", Range(0,1)) = 1 }
 SubShader {
  Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
  Cull Off ZWrite Off
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   float _Daylight;
   struct appdata {float4 vertex:POSITION;};
   struct v2f {float4 pos:SV_POSITION;float3 dir:TEXCOORD0;};
   v2f vert(appdata v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.dir=v.vertex.xyz;return o;}
   fixed4 frag(v2f i):SV_Target {
    float3 d=normalize(i.dir);
    float t=saturate(d.y*1.35);
    fixed3 top=lerp(fixed3(.08,.14,.25),fixed3(.36,.63,.79),_Daylight);
    fixed3 horizon=lerp(fixed3(.20,.22,.33),fixed3(.84,.89,.76),_Daylight);
    fixed3 ground=lerp(fixed3(.11,.15,.13),fixed3(.56,.64,.45),_Daylight);
    fixed3 c=d.y>=0?lerp(horizon,top,t):lerp(horizon,ground,saturate(-d.y*3));
    float sun=pow(saturate(dot(d,normalize(float3(.45,.55,.68)))),1400);
    return fixed4(c+sun*fixed3(1,.69,.38)*_Daylight,1);
   }
   ENDCG
  }
 }
}
