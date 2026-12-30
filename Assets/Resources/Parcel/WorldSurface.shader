Shader "Parcel/WorldSurface" {
 Properties {
  _Color ("Color", Color) = (1,1,1,1)
  _MainTex ("Surface", 2D) = "white" {}
  _WorldTexture ("World texture scale", Float) = 0
  _Metallic ("Metallic", Range(0,1)) = 0
  _Glossiness ("Smoothness", Range(0,1)) = .18
  _EmissionColor ("Emission", Color) = (0,0,0,0)
  _InstanceColor ("Instance tint", Color) = (1,1,1,1)
 }
 SubShader {
  Tags { "RenderType"="Opaque" "Queue"="Geometry" }
  LOD 250
  Cull Off
  CGPROGRAM
  #pragma target 3.0
  #pragma surface surf Standard fullforwardshadows addshadow
  #pragma multi_compile_instancing
  sampler2D _MainTex;
  half _WorldTexture;
  half _Metallic;
  half _Glossiness;
  fixed4 _Color;
  fixed4 _EmissionColor;
  UNITY_INSTANCING_BUFFER_START(Props)
   UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceColor)
  UNITY_INSTANCING_BUFFER_END(Props)
  struct Input {
   float2 uv_MainTex;
   float3 worldPos;
   float3 worldNormal;
   float4 color : COLOR;
  };
  void surf (Input IN, inout SurfaceOutputStandard o) {
   fixed4 tex;
   if (_WorldTexture > 0.001) {
    float3 weight = pow(abs(normalize(IN.worldNormal)), 5);
    weight /= max(dot(weight, float3(1,1,1)), .0001);
    float3 p = IN.worldPos * _WorldTexture;
    tex = tex2D(_MainTex, p.zy)*weight.x + tex2D(_MainTex, p.xz)*weight.y + tex2D(_MainTex, p.xy)*weight.z;
   } else tex = tex2D(_MainTex, IN.uv_MainTex);
   fixed4 tint = UNITY_ACCESS_INSTANCED_PROP(Props, _InstanceColor);
   o.Albedo = tex.rgb * _Color.rgb * tint.rgb * IN.color.rgb;
   o.Metallic = _Metallic;
   o.Smoothness = _Glossiness;
   o.Emission = _EmissionColor.rgb;
   o.Alpha = 1;
  }
  ENDCG
 }
 FallBack "Diffuse"
}
