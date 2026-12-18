Shader "Skyborne/Dialogue"
{
    Properties { _MainTex ("Atlas", 2D) = "white" {} _Color ("Ink", Color) = (1,1,1,1)
        [HideInInspector] _DepthTest ("Depth test", Float) = 4 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [_DepthTest] Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct varyings { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            sampler2D _MainTex;
            fixed4 _Color;
            float4 _MainTex_TexelSize;
            varyings vert(appdata v)
            {
                varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }
            fixed4 frag(varyings i):SV_Target
            {
                // An ink edge follows the glyphs, leaving all of the space between words clear.
                float2 d = _MainTex_TexelSize.xy*2.7;
                half face = tex2D(_MainTex,i.uv).a;
                half rim = max(max(tex2D(_MainTex,i.uv+d).a,tex2D(_MainTex,i.uv-d).a),
                               max(tex2D(_MainTex,i.uv+float2(d.x,-d.y)).a,tex2D(_MainTex,i.uv+float2(-d.x,d.y)).a));
                half opacity = face+(1-face)*rim*.88;
                return half4(lerp(half3(.028,.04,.056), i.color.rgb, face/max(opacity,.001)),opacity*i.color.a);
            }
            ENDCG
        }
    }
}
