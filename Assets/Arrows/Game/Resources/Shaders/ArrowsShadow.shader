// Hard drop shadow of a cable: a flat ribbon drawn on the board, offset toward the lower right by the mesh builder. Alpha-blended, depth-tested
// (so it never shows through cables or the bezel) and clipped like the cable itself.
Shader "Arrows/CableShadow"
{
    Properties
    {
        _ShadowColor ("Shadow", Color) = (0, 0, 0, 0.44)
        _ClipRect ("Play area (world xz)", Vector) = (-1000, -1000, 1000, 1000)
        _SlotRect ("Exit slot (world xz)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShadowColor;
                float4 _ClipRect;
                float4 _SlotRect;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                bool inBoard = all(p >= _ClipRect.xy) && all(p <= _ClipRect.zw);
                bool inSlot = all(p >= _SlotRect.xy) && all(p <= _SlotRect.zw);
                clip((inBoard || inSlot) ? 1.0 : -1.0);
                return _ShadowColor;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
