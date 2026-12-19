shader_type spatial;
render_mode unshaded, cull_back;
uniform vec4 paint : source_color = vec4(1.0);
uniform float emissive : hint_range(0.0, 3.0) = 0.0;
uniform float ice : hint_range(0.0, 1.0) = 0.0;
uniform float deck = 0.0;
uniform float cabin = 0.0;
uniform vec3 guide_glow = vec3(0.02, 0.18, 0.21);
uniform sampler2D ice_map : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D metal_map : source_color, filter_linear_mipmap, repeat_enable;
varying vec3 world;
varying vec3 world_normal;
varying vec3 local_position;

vec3 surface_map(sampler2D map, vec3 point, vec3 normal) {
    vec3 weights = abs(normal);
    weights *= weights;
    weights /= max(0.001, dot(weights, vec3(1.0)));
    return texture(map, point.zy).rgb * weights.x + texture(map, point.xz).rgb * weights.y +
        texture(map, point.xy).rgb * weights.z;
}

void vertex() {
    local_position = VERTEX;
    world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    world_normal = normalize(MODEL_NORMAL_MATRIX * NORMAL);
}

void fragment() {
    vec3 normal = normalize(world_normal);
    vec3 view = normalize(CAMERA_POSITION_WORLD - world);
    float light = 0.53 + 0.47 * clamp(dot(normal, vec3(-0.25, 0.83, 0.5)), 0.0, 1.0);
    float rim = pow(1.0 - clamp(abs(dot(normal, view)), 0.0, 1.0), 4.0);
    float ribs = 0.5 + 0.5 * cos((world.z - 12.0) * 0.3927);
    float lamp = 0.62 + 0.38 * ribs;
    vec3 surface = paint.rgb * light;
    if (ice > 0.0) {
        vec3 detail = surface_map(ice_map, world * vec3(0.29, 0.24, 0.17), normal);
        vec3 fine = surface_map(ice_map, world * vec3(0.91, 0.74, 0.49) + 0.36, normal);
        surface *= 0.50 + detail * 1.65 + fine * 0.24;
        surface += (detail * 0.22 + vec3(0.018, 0.043, 0.066)) * rim * lamp;
    } else if (emissive < 1.0) {
        vec3 position = mix(world * 0.46, local_position * 1.1, cabin);
        float grain = dot(surface_map(metal_map, position, normal), vec3(0.24, 0.56, 0.2));
        surface *= light * (0.62 + grain * 1.30);
        surface += vec3(0.022, 0.047, 0.066) * rim * lamp;
        if (deck > 0.0) {
            float seam = abs(fract((world.z - 11.6) / 4.0) - 0.5);
            float edge = smoothstep(0.479, 0.496, seam);
            float panel = 0.94 + 0.12 * fract(floor((world.z - 9.6) / 4.0) * 0.618);
            surface *= panel * (1.0 - 0.36 * edge);
            float bounce = exp(-abs(abs(world.x) - 4.93) * 2.45);
            surface += guide_glow * bounce * (0.46 + 0.54 * ribs);
            surface += vec3(0.045, 0.105, 0.13) * rim * ribs * 0.7;
        }
    }
    ALBEDO = mix(surface, paint.rgb, min(emissive, 1.0)) + paint.rgb * max(0.0, emissive - 1.0);
}
