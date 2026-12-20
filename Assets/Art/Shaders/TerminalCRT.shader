Shader "Hidden/Dator/Terminal CRT"
{
    Properties
    {
        _MainTex ("Camera frame", 2D) = "white" {}
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Fragment
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _Tube;
            float4 _Beam;
            float4 _Optics;
            float4 _Vignette;
            float4 _Cells;
            float4 _Waves;
            float4 _Mouse;
            float4 _MouseEffect;
            float4 _MouseShape;
            float4 _FrameShift;

            float Aperture(float Cell, float Gap, float Diffusion)
            {
                float Distance = abs(frac(Cell) - 0.5);
                float Width = max(fwidth(Cell) * 0.45, 0.001) + Diffusion * 0.24;
                float Edge = (1.0 - Gap) * 0.5;
                return lerp(1.0 - smoothstep(Edge - Width, Edge + Width, Distance),
                    1.0 - Gap, max(smoothstep(0.55, 1.15, fwidth(Cell)), Diffusion));
            }

            half4 Fragment(v2f_img Input) : SV_Target
            {
                float2 Centered = (Input.uv - _FrameShift.xy - 0.5) * _MainTex_TexelSize.zw;
                float2 Rotated = float2(dot(Centered, _FrameShift.zw),
                    Centered.y * _FrameShift.z - Centered.x * _FrameShift.w);
                float2 Glass = Rotated * (2.0 / _MainTex_TexelSize.zw);
                // The same glass-to-frame map is used by the pointer raycasters.
                float2 Frame = Glass * (1.0 + _Tube.x * Glass.yx * Glass.yx) * _Tube.y;
                float2 UV = Frame * 0.5 + 0.5;
                float2 Texel = abs(_MainTex_TexelSize.xy);
                float2 Pixel = UV * _MainTex_TexelSize.zw;

                float2 Corner = max(abs(Glass) - (1.0 - _Tube.z), 0.0);
                float Edge = 1.0 - max(abs(Frame.x), abs(Frame.y));
                float SoftEdge = Texel.y * _Optics.x;
                float Screen = 1.0;
                if (_Optics.w > 0.5)
                {
                    // Mirror the source at the curved boundary. The phosphor grid continues across it.
                    UV = 1.0 - abs(frac(UV * 0.5) * 2.0 - 1.0);
                }
                else
                {
                    Screen = smoothstep(0.0, SoftEdge, Edge) *
                        (1.0 - smoothstep(_Tube.z, _Tube.z + SoftEdge, length(Corner)));
                }

                float Aspect = _MainTex_TexelSize.z * Texel.y;
                float2 Cursor = (Input.uv - _Mouse.xy) * float2(Aspect, 1.0);
                float2 Axis = _MouseShape.xy;
                float2 Across = float2(-Axis.y, Axis.x);
                float2 Local = float2(dot(Cursor, Axis), dot(Cursor, Across)) / _Mouse.w;
                Local.x /= _MouseShape.z;
                float Pressure = exp2(-3.2 * dot(Local, Local)) * _Mouse.z;
                float Diffusion = Pressure * _MouseShape.w;

                // Diffraction bends the phosphor pattern, while the scene sample stays aligned with input.
                float2 P = Glass * float2(Aspect, 1.0);
                float T = _Waves.z;
                float First = (P.x * 2.7 + P.y * 4.2 + sin(P.x * 2.3 - P.y * 2.0 + T) * 1.30) * _Waves.y + T;
                float Second = (P.y * 2.1 - P.x + cos(P.x * 3.6 + P.y * 1.7 - T)) * _Waves.y - T;
                // A smooth pull and a transverse sag crease the grid without creating concentric rings.
                float2 Dent = Axis * Local.x * 0.55 + Across * (Local.y - 0.48 - 0.18 * Local.x);
                float2 Ripple = float2(sin(First), cos(Second)) * _Waves.w +
                    Dent * Pressure * _MouseEffect.x;
                float2 Matrix = (Pixel + Ripple) / _Cells.xy;
                float2 Subcell = float2(Matrix.x * 3.0, Matrix.y);
                float Grid = Aperture(Subcell.x, _Cells.z, Diffusion) * Aperture(Subcell.y, _Cells.z, Diffusion);
                float3 Subpixel = 0.5 + 0.5 * cos((Matrix.x - float3(0.1667, 0.5, 0.8333)) * 6.2831853);
                Subpixel = lerp(Subpixel, 0.5, max(smoothstep(0.3, 0.6, fwidth(Matrix.x)), Diffusion));
                half3 Mask = lerp(1.0, Subpixel * 1.12 + 0.1, _MouseEffect.z);

                float2 Fringe = Glass * (dot(Glass, Glass) * 0.5 * _Tube.w) * Texel;
                half3 Signal = tex2D(_MainTex, saturate(UV)).rgb;
                Signal.r = tex2D(_MainTex, saturate(UV + Fringe)).r;
                Signal.b = tex2D(_MainTex, saturate(UV - Fringe)).b;

                float2 Spare = Texel * (_Optics.y + abs(sin(Second)) * _Waves.w * 0.5 +
                    Diffusion * 5.0);
                half3 Neighbor = (
                    tex2D(_MainTex, saturate(UV + float2(Spare.x, 0.0))).rgb +
                    tex2D(_MainTex, saturate(UV - float2(Spare.x, 0.0))).rgb +
                    tex2D(_MainTex, saturate(UV + float2(0.0, Spare.y))).rgb +
                    tex2D(_MainTex, saturate(UV - float2(0.0, Spare.y))).rgb) * 0.25;
                half3 Phosphor = max(Neighbor - _Beam.z, 0.0) * _Beam.w;

                float Bands = First + sin(Second) + Pressure * (Local.y - 0.65 * Local.x) * 1.5;
                half3 Spectrum = cos(Bands + float3(0.0, 2.0944, 4.1888));
                float Tint = saturate(_Waves.x + Pressure * _MouseEffect.y);
                float Luma = dot(Signal, half3(0.2126, 0.7152, 0.0722));
                float Emission = Luma * 0.24 + 0.036 * smoothstep(0.0, 0.045, Luma);
                half3 Iridescent = (0.50 + Spectrum * 0.50) * Emission * Tint;

                float Gap = 0.5 + 0.5 * cos(Pixel.y * (6.2831853 / _Beam.x));
                float Scan = 1.0 - Gap * Gap * _Beam.y;
                float Shade = 1.0 - _Vignette.x * smoothstep(_Vignette.y,
                    _Vignette.y + _Vignette.z, length(Glass));
                float CellLight = lerp(1.0, Grid, _Cells.w);

                return half4(((Signal + Iridescent) * Mask * Scan * CellLight * _Optics.z + Phosphor) * Shade * Screen, 1.0);
            }
            ENDCG
        }
    }

    Fallback Off
}
