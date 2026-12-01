#version 330
// The lit shader of the game, see lighting.sd: a warm sun with a soft edge to its shade, light from the sky above and
// warmer light bounced off the ground below, a rim of light round the edges of heroes and cars, a little shine, and a
// haze in the distance. The colors come out a bit richer than they are, like paint. At night the street lamps light the
// ground under them, and what is near it, from above. Where something stands between a point and the sun, the point is
// in its shadow (the shadow map of shadows.sd). In the shadow pass it writes how far from the sun it is instead
in vec3 fragPosition;
in vec2 fragTexCoord;
in vec3 fragNormal;

uniform sampler2D texture0;
uniform vec4 colDiffuse;
uniform vec3 viewPos;
uniform vec3 sunDirection;
uniform vec3 sunColor;
uniform vec3 skyColor;
uniform vec3 groundColor;
uniform vec3 rimColor;
uniform vec3 hazeColor;

// The street lamps: where their bulbs are, how much they are on (0 by day), and their warm color
#define MAX_LAMPS 24
uniform vec3 lampPositions[MAX_LAMPS];
uniform int lampCount;
uniform float lampStrength;
uniform vec3 lampColor;

// The shadow map: depths from the sun, encoded into red, green and blue
uniform int shadowPass;         // 1 while the shadow map is drawn
uniform sampler2D shadowMap;
uniform mat4 lightViewProj;
uniform float shadowTexel;      // One texel of the map, in its coordinates
uniform float shadowWorldTexel; // and on the ground, in meters
uniform float shadowBias;

vec3 packDepth(float depth) {
    vec3 encoded = fract(depth * vec3(1.0, 255.0, 65025.0));
    encoded -= encoded.yzz * vec3(1.0 / 255.0, 1.0 / 255.0, 0.0);
    return encoded;
}

float unpackDepth(vec3 encoded) {
    return dot(encoded, vec3(1.0, 1.0 / 255.0, 1.0 / 65025.0));
}

// 1 when a point of the map, at a depth, is nearer the sun than what the map has there, else 0
float litAt(vec2 uv, float depth) {
    return depth <= unpackDepth(texture(shadowMap, uv).rgb) ? 1.0 : 0.0;
}

// The same, blended between the four texels round a point, as by their distance: the edge of a shadow goes across a
// texel smoothly instead of in steps
float litBetween(vec2 uv, float depth) {
    vec2 st = uv / shadowTexel - 0.5;
    vec2 f = fract(st);
    vec2 base = (floor(st) + 0.5) * shadowTexel;
    float a = litAt(base, depth);
    float b = litAt(base + vec2(shadowTexel, 0.0), depth);
    float c = litAt(base + vec2(0.0, shadowTexel), depth);
    float d = litAt(base + vec2(shadowTexel, shadowTexel), depth);
    return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

// How much of the sun reaches a point: 1 in the open, 0 in shadow, and between at the edges. The point is looked up a
// little off its surface, along its normal, by more where the sun grazes it, so a surface doesn't shade itself; and the
// edges are softened by looking round it
float sunlight(vec3 position, vec3 normal, vec3 toLight) {
    float grazing = 1.0 - clamp(dot(normal, toLight), 0.0, 1.0);
    vec3 lifted = position + normal * shadowWorldTexel * (1.0 + 2.0 * grazing);
    vec4 light = lightViewProj * vec4(lifted, 1.0);
    vec3 p = light.xyz / light.w * 0.5 + 0.5;
    if (p.x <= 0.0 || p.x >= 1.0 || p.y <= 0.0 || p.y >= 1.0 || p.z >= 1.0) return 1.0;
    float depth = p.z - shadowBias;
    float lit = 0.0;
    for (int x = -1; x <= 1; x++) {
        for (int y = -1; y <= 1; y++) {
            lit += litBetween(p.xy + vec2(x, y) * shadowTexel, depth);
        }
    }
    return lit / 9.0;
}

out vec4 finalColor;

void main() {
    if (shadowPass == 1) {
        finalColor = vec4(packDepth(gl_FragCoord.z), 1.0);
        return;
    }
    vec4 base = texture(texture0, fragTexCoord) * colDiffuse;

    vec3 normal  = normalize(fragNormal);
    vec3 toLight = normalize(-sunDirection);
    vec3 toEye   = normalize(viewPos - fragPosition);

    // The sun wraps a little round to the dark side, so shade is soft and never flat
    float diffuse = smoothstep(0.0, 1.0, clamp((dot(normal, toLight) + 0.3) / 1.3, 0.0, 1.0));
    diffuse *= mix(0.12, 1.0, sunlight(fragPosition, normal, toLight));     // A little of the sun still in the shade
    vec3 ambient  = mix(groundColor, skyColor, normal.y * 0.5 + 0.5);
    float specular = pow(max(dot(normal, normalize(toLight + toEye)), 0.0), 28.0) * 0.16;

    // A rim on what stands up, strongest on the side of the sun
    float rim = pow(1.0 - max(dot(normal, toEye), 0.0), 3.0) * (1.0 - abs(normal.y)) * (0.35 + 0.65 * diffuse);

    vec3 color = base.rgb * (ambient + sunColor * diffuse) + sunColor * specular * diffuse + rimColor * rim * 0.45;

    // The lamps, each a light that shines down: brightest right under it, fading out at about 20 meters
    if (lampStrength > 0.0) {
        vec3 lamps = vec3(0.0);
        for (int i = 0; i < lampCount; i++) {
            vec3 toLamp = lampPositions[i] - fragPosition;
            float dist = length(toLamp);
            if (dist > 24.0) continue;
            vec3 dir = toLamp / dist;
            float cone = smoothstep(0.3, 0.85, dir.y);                   // From above: a pool on the ground
            float falloff = 1.0 - smoothstep(8.0, 22.0, dist);
            float facing = clamp(dot(normal, dir) * 0.7 + 0.3, 0.0, 1.0);
            lamps += lampColor * (cone * falloff * facing);
        }
        color += base.rgb * lamps * lampStrength * 1.6;
    }

    float grey = dot(color, vec3(0.299, 0.587, 0.114));
    color = mix(vec3(grey), color, 1.15);

    float haze = clamp((length(viewPos - fragPosition) - 160.0) / 280.0, 0.0, 0.7);
    finalColor = vec4(mix(color, hazeColor, haze), base.a);
}
