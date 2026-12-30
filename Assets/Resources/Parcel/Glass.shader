Shader "Parcel/Glass" {
 Properties { _Color ("Glass", Color) = (.6,.8,.82,.22) }
 SubShader {
  Tags {"Queue"="Transparent" "RenderType"="Transparent"}
  ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   fixed4 _Color;
   struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
   struct v2f { float4 pos : SV_POSITION; float3 worldPos : TEXCOORD0; float3 normal : TEXCOORD1; };
   v2f vert(appdata v) { v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.worldPos=mul(unity_ObjectToWorld,v.vertex).xyz; o.normal=UnityObjectToWorldNormal(v.normal); return o; }
   fixed4 frag(v2f i):SV_Target { float f=pow(1-saturate(abs(dot(normalize(i.normal),normalize(_WorldSpaceCameraPos-i.worldPos)))),3); return fixed4(lerp(_Color.rgb,fixed3(.86,.95,1),f),saturate(_Color.a+f*.42)); }
   ENDCG
  }
 }
}
