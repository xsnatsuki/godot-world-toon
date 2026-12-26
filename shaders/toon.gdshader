shader_type spatial;
render_mode diffuse_lambert_wrap, specular_disabled;

// Toon shader sederhana ala anime/Genshin:
// - pencahayaan diffuse bertingkat (2-3 step)
// - rim light lembut di tepi objek
uniform vec4 albedo : source_color = vec4(1.0);
uniform vec4 shadow_tint : source_color = vec4(0.62, 0.68, 0.92, 1.0);
uniform float rim_strength : hint_range(0.0, 1.0) = 0.35;
uniform vec4 rim_color : source_color = vec4(1.0, 0.98, 0.9, 1.0);

void fragment() {
	ALBEDO = albedo.rgb;
	ROUGHNESS = 1.0;
}

void light() {
	float ndl = dot(NORMAL, LIGHT) * 0.5 + 0.5; // wrap lighting
	float step_light = smoothstep(0.35, 0.42, ndl) * 0.55
		+ smoothstep(0.68, 0.75, ndl) * 0.45;
	vec3 lit = mix(shadow_tint.rgb, vec3(1.0), step_light);
	// Faktor 0.62 menjaga total cahaya (ambient + diffuse) tidak meledak putih.
	DIFFUSE_LIGHT += lit * LIGHT_COLOR * ATTENUATION * 0.4;

	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	DIFFUSE_LIGHT += rim_color.rgb * rim * rim_strength * ATTENUATION * 0.4;
}
