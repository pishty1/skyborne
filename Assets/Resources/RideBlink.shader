Shader "Skyborne/Ride blink"
{
    Properties
    {
        _Opacity ("Blink", Range(0,1)) = 0
        _Glide ("Glide shade", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Overlay+20" "RenderType"="Transparent" }
        Cull Front ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct appdata { float4 vertex:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct varyings { float4 pos:SV_POSITION; float3 ray:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            half _Opacity, _Glide;
            varyings vert(appdata v)
            {
                varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.ray = UnityObjectToViewPos(v.vertex);
                return o;
            }
            fixed4 frag(varyings i):SV_Target
            {
                float eccentricity = length(i.ray.xy) / max(.001, -i.ray.z);
                half edge = smoothstep(.60, 1.18, eccentricity) * .48h * _Glide;
                return fixed4(.021, .043, .06, max(_Opacity, edge));
            }
            ENDCG
        }
    }
}
