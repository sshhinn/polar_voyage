shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
uniform float elapsed;

void fragment() {
    float height = 1.0 - UV.y;
    float side = UV.x * 2.0 - 1.0;
    float drift = sin(height * 11.0 - elapsed * 4.1) * (0.09 + height * 0.12);
    float plume = 1.0 - smoothstep(0.10, 0.43 + height * 0.51, abs(side - drift));
    float billow = 0.56 + 0.25 * sin(height * 23.0 - elapsed * 9.0 + sin(side * 7.0) * 2.0)
        + 0.19 * cos(height * 43.0 - elapsed * 15.0 + side * 11.0);
    ALBEDO = mix(vec3(0.57, 0.82, 0.97), vec3(0.86, 0.94, 1.0), billow);
    ALPHA = plume * clamp(billow, 0.0, 1.0) * (1.0 - smoothstep(0.56, 1.0, height))
        * smoothstep(0.0, 0.08, height) * 0.69;
}
