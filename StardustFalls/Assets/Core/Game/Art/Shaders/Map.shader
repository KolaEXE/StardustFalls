Shader "StardustFalls/Map"
{
    Properties { _MainTex ("Map", 2D) = "black" {} }

    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off ZWrite Off ZTest Always

            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _View;     // xy = cellules visibles, zw = taille de la parcelle
            float4 _Center;   // cellule au centre
            float4 _Rotation; // cos, sin
            float _Round;

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 p = i.uv - 0.5;
                float radius = length(p);
                if (_Round > 0.5 && radius > 0.5) discard;

                float2 q = p * _View.xy;
                float2 cell = _Center.xy + float2(_Rotation.x * q.x + _Rotation.y * q.y,
                                                  _Rotation.x * q.y - _Rotation.y * q.x);
                float2 uv = cell / _View.zw;

                fixed4 background = fixed4(0.05, 0.06, 0.09, 0.85);
                fixed4 color = tex2D(_MainTex, uv);
                if (any(uv < 0) || any(uv > 1) || color.a < 0.5) color = background;

                if (_Round > 0.5 && radius > 0.485) color = fixed4(0.85, 0.85, 0.85, 1); // bordure
                return color;
            }
            ENDCG
        }
    }
}
