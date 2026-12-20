Shader "Dator/UI/Clock Dial Palette"
{
    Properties
    {
        [PerRendererData] _MainTex ("Dial", 2D) = "white" {}
        _SourceColor ("Original Petal", Color) = (1, 0.670588, 0.388235, 1)
        _PetalColor ("Blue Petal", Color) = (0.28, 0.56, 1, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "CanUseSpriteAtlas" = "True" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "UnityCG.cginc"

            struct VertexInput
            {
                float4 Position : POSITION;
                float2 UV : TEXCOORD0;
                fixed4 Color : COLOR;
            };

            struct Varyings
            {
                float4 Position : SV_POSITION;
                float2 UV : TEXCOORD0;
                fixed4 Color : COLOR;
            };

            sampler2D _MainTex;
            float4 _SourceColor;
            float4 _PetalColor;

            Varyings Vertex(VertexInput Input)
            {
                Varyings Output;
                Output.Position = UnityObjectToClipPos(Input.Position);
                Output.UV = Input.UV;
                Output.Color = Input.Color;
                return Output;
            }

            fixed4 Fragment(Varyings Input) : SV_Target
            {
                fixed4 Dial = tex2D(_MainTex, Input.UV);
                // Point sampling keeps the other three petals and the pixel outline unchanged.
                float3 Delta = abs(Dial.rgb - _SourceColor.rgb);
                float Match = 1.0 - step(0.035, max(Delta.r, max(Delta.g, Delta.b)));
                Dial.rgb = lerp(Dial.rgb, _PetalColor.rgb, Match);
                return Dial * Input.Color;
            }
            ENDCG
        }
    }
}
