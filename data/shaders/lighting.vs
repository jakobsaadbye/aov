#version 330
// The lit shader of the game: the sun, light from the sky and the ground, a rim light and a haze. See lighting.sd. What
// is drawn with windStrength above 0, the trees, sways in the wind: the higher above its foot, the more
in vec3 vertexPosition;
in vec2 vertexTexCoord;
in vec3 vertexNormal;

uniform mat4 mvp;
uniform mat4 matModel;
uniform mat4 matNormal;
uniform float windStrength;
uniform float time;

out vec3 fragPosition;
out vec2 fragTexCoord;
out vec3 fragNormal;

void main() {
    vec3 position = vertexPosition;
    if (windStrength > 0.0) {
        // The crown moves, the trunk hardly: by the square of the height above where the leaves start. Each tree is a
        // little out of step with the others, by where it stands, and gusts come on top of the slow sway
        float height = max(position.y - 2.2, 0.0);
        float phase = matModel[3][0] * 0.11 + matModel[3][2] * 0.07;
        vec3 sway = vec3(sin(time * 1.6 + phase) + 0.35 * sin(time * 3.7 + phase * 2.0), 0.0, 0.6 * cos(time * 1.2 + phase * 1.3));
        position += sway * height * height * 0.018 * windStrength;
    }
    fragPosition = vec3(matModel * vec4(position, 1.0));
    fragTexCoord = vertexTexCoord;
    fragNormal   = normalize(vec3(matNormal * vec4(vertexNormal, 0.0)));
    gl_Position  = mvp * vec4(position, 1.0);
}
