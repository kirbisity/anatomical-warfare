// What steel mirrors in the official look (slice L1): the page bakes a small cube of the place's own sky (looks/probe-lite.js probeLiteBakeCube: the hall's lamps, or the day's) or, in the
// open air, an equirectangular picture of the sky table with the land under the horizon (env/index.js envSteelSky) and prefilters it. Here a sphere round a camera at the origin is drawn
// into a cube render texture (EnvSteel.cs), so the cube's faces are Unity's whatever its convention is; the radiance is the same function of the JS-axes direction.
//   kind 0: the open air: the sky table over the horizon, broken cloud laid in by the share of the sky it covers, the land under it lit as the land is (envSteelSky)
//   kind 1: a hall: probeLiteHall
Shader "Hacs/SteelCube"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "HacsEnv.cginc"

            float _SteelKind;
            float3 _SteelCloud;      // the cloud's mean colour as seen from below
            float _SteelCovered;     // the share of the sky the cloud covers
            float _SteelEdge;        // sqrt(1 - the sky the ground sees)
            float3 _SteelLandLit;    // what the cloud leaves of the sun on the land, by colour
            float3 _HallBase, _HallPanel, _HallBounce;

            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            float3 skyAt(float3 d)
            {
                // air.js envSkyAt: below the horizon the land, lit by the sky and the sun, about as dark as grass
                float down = min(1.0, max(-d.y, 0.0) * 3.0);
                float3 sky = envSky(float3(d.x, max(d.y, 0.0), d.z));
                return d.y < 0.0 ? lerp(sky, uEnvBounce * 1.6, down) : sky;
            }

            float3 openAir(float3 d)
            {
                float3 colour = skyAt(d);
                if (d.y < 0.0)
                {
                    float down = min(1.0, -d.y * 3.0);
                    colour *= 1.0 + (_SteelLandLit - 1.0) * down;
                }
                else
                {
                    float seen = HacsSmooth(_SteelEdge - 0.05, _SteelEdge + 0.05, d.y);
                    float3 ground = skyAt(float3(d.x, -1.0, d.z)) * _SteelLandLit;
                    float3 sky = colour + (_SteelCloud - colour) * _SteelCovered;
                    colour = ground + (sky - ground) * seen;
                }
                return colour;
            }

            float3 hall(float3 d)
            {
                float panel = max(0.0, d.y - 0.45) / 0.55;
                float warm = pow(panel, 2.5);
                float lamps = (d.y - 0.35) * 6.0;
                float ringLights = exp(-lamps * lamps) * (0.5 + 0.5 * cos(atan2(d.z, d.x) * 4.0));
                float floor_ = HacsSmooth(0.0, 0.3, -d.y);
                float3 v = _HallBase + _HallPanel * warm + _HallPanel * 0.35 * ringLights;
                return lerp(v, _HallBounce, floor_);
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(HacsDirJs(i.dir));
                return float4(_SteelKind < 0.5 ? openAir(d) : hall(d), 1.0);
            }
            ENDCG
        }
    }
}
