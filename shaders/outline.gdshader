shader_type spatial;
// Outline inverted-hull ala Zenless Zone Zero: siluet tegas nyaris hitam,
// digambar sebagai next_pass di atas material toon utama.
render_mode cull_front, diffuse_lambert, specular_disabled;

uniform vec4 outline_color : source_color = vec4(0.05, 0.05, 0.07, 1.0);
uniform float outline_width = 0.012;

void vertex() {
	VERTEX += NORMAL * outline_width;
}

void fragment() {
	ALBEDO = outline_color.rgb;
	ROUGHNESS = 1.0;
}
