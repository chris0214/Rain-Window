# -*- coding: utf-8 -*-
"""
VRChat RainWindow V3 — Houdini 22 Seamless 5-Layer Flow + Macro Impact Splash Baker
100% Original / Open-Source Friendly (MIT / CC0 assets)

Builds TWO clean Houdini 22 nodes:
  1. /obj/VRCRainWindow_V3_FlowBaker
     - True Time-Folded 64-Frame Seamless Loop (Frame 63 -> Frame 0 bit-for-bit continuous, ZERO ghosting!)
     - 5 distinct physical flow tiers (L1 Drizzle -> L5 Heavy Storm)
     - RGBA Single-Texture Packing: R=Nx, G=Ny, B=Feathered WipeMask, A=Water Height/Alpha
     - Exports BOTH 4K (4096x4096) and normal-renormalized 2K (2048x2048) packs simultaneously!

  2. /obj/VRCRainWindow_V3_ImpactBaker
     - High-Speed Macro Single-Drop Impact Splash Simulation (4 distinct impact styles x 16 frames = 8x8 atlas)
     - Real kinetic pancake impact -> starburst splash crown & ripple ring -> 2-5 satellite micro-beads
       -> damped surface-tension elastic recoil -> settled organic droplet + satellite beads
     - RGBA Single-Texture Packing: R=Nx, G=Ny, B=Transient Splash/Crown Energy, A=Droplet & Satellite Height/Alpha
     - Exports BOTH 4K (512px/drop!) and 2K (256px/drop!) packs simultaneously!
"""

import os
import struct
import zlib
import hou

try:
    import numpy as np
except ImportError:
    np = None

FLOW_NODE_NAME = "VRCRainWindow_V3_FlowBaker"
IMPACT_NODE_NAME = "VRCRainWindow_V3_ImpactBaker"
# Per-tier optical flow encoding ceiling (must match kFlowMaxMotionUV[5] in VRCRainWindowCommon.cginc!)
# Gives 2.5x finer sub-pixel precision on slow drizzle (L1/L2) AND zero clamping on fast storm drops (L4/L5)!
FLOW_TIER_MAX_MOTION_UV = {
    "Tex_Flow_L1_Drizzle": 0.04,
    "Tex_Flow_L2_LightRain": 0.06,
    "Tex_Flow_L3_MediumRain": 0.10,
    "Tex_Flow_L4_HeavyRain": 0.13,
    "Tex_Flow_L5_StormTorrent": 0.22,
}
MAX_MOTION_UV = 0.22   # Fallback ceiling if layer_name is custom
MOTION_FRAME_RES = 128 # 8x8 frames * 128 = 1024x1024 per slice -> 1024x5120 (1x5 native Texture2DArray)
_THIS_DIR = os.path.dirname(os.path.abspath(__file__))
DEFAULT_V3_OUT = os.path.normpath(
    os.path.join(_THIS_DIR, "..", "..", "Assets", "RainWindow", "Textures", "HoudiniRain_V3")
).replace("\\", "/")


# ============================================================================
# Shared Lossless PNG Writer & Normal-Safe 4K -> 2K Downsampler
# ============================================================================

def _png_chunk(chunk_type, data):
    chunk = chunk_type + data
    crc = zlib.crc32(chunk) & 0xFFFFFFFF
    return struct.pack(">I", len(data)) + chunk + struct.pack(">I", crc)


def write_png_rgba(filepath, img_u8):
    """Write (H, W, 4) uint8 numpy array as standard lossless RGBA PNG."""
    h, w, ch = img_u8.shape
    assert ch == 4
    ihdr = struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)
    raw_rows = np.empty((h, w * 4 + 1), dtype=np.uint8)
    raw_rows[:, 0] = 0
    raw_rows[:, 1:] = img_u8.reshape(h, w * 4)
    compressed = zlib.compress(raw_rows.tobytes(), level=6)
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    with open(filepath, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n")
        f.write(_png_chunk(b"IHDR", ihdr))
        f.write(_png_chunk(b"IDAT", compressed))
        f.write(_png_chunk(b"IEND", b""))


def downsample_packed_rgba_2x(atlas_f32):
    """
    2x2 box downsample an (H, W, 4) float32 packed RGBA atlas (R=Nx, G=Ny, B=Mask, A=Height),
    clamping & preserving unit tangent-normal integrity so 2K normals stay crisp & unbiased!
    """
    h, w, _ = atlas_f32.shape
    h2, w2 = h // 2, w // 2
    blk = atlas_f32.reshape(h2, 2, w2, 2, 4).mean(axis=(1, 3))
    # Ensure Nx, Ny stay valid within unit disk
    nx = blk[:, :, 0] * 2.0 - 1.0
    ny = blk[:, :, 1] * 2.0 - 1.0
    l2 = nx * nx + ny * ny
    over = l2 > 0.98
    if np.any(over):
        inv = np.sqrt(0.98 / np.maximum(l2[over], 1e-6))
        nx[over] *= inv
        ny[over] *= inv
        blk[:, :, 0] = nx * 0.5 + 0.5
        blk[:, :, 1] = ny * 0.5 + 0.5
    return np.clip(blk, 0.0, 1.0)


def f32_to_u8_rgba(arr_f32):
    return np.clip(np.rint(arr_f32 * 255.0), 0, 255).astype(np.uint8)


# ============================================================================
# PART 1: VEX Kernels for True Seamless 64-Frame Time-Folded Flow Layers
# ============================================================================

VEX_FLOW_SPAWN_WINDOW = r"""
// Time-Folded Seamless Loop Spawner (Run Over: Detail, inside Solver SOP)
// Particles ONLY spawn during sim frames [1 .. loop_sim_frames] so folding
// sim[t] + sim[t + loop_sim_frames] creates a 100.000% bit-for-bit seamless loop!

int loop_len = chi("loop_sim_frames"); // 128 sim frames -> 64 output frames @ step 2
if (@Frame < 1 || @Frame > loop_len)
    return;

float rate = chf("spawn_rate");
float seed = chf("seed") + @Frame * 23.17;
float drop_scale = chf("drop_scale");
float flow_bias = chf("flow_bias"); // Higher on L4/L5 so streams launch actively

float r_frac = rand(seed * 3.7);
int count = int(floor(rate)) + (r_frac < frac(rate) ? 1 : 0);

for (int i = 0; i < count; i++)
{
    float s = seed + i * 31.41;
    float r1 = rand(s + 1.1);
    float r2 = rand(s + 2.3);
    float r3 = rand(s + 3.7);
    float r4 = rand(s + 5.9);

    vector pos = set(r1 - 0.5, r2 - 0.5, 0.0);
    // Natural cluster mask -> dry breathing patches even on medium rain
    float cl = noise(pos * 3.2 + set(chf("seed"), 2.1, 0.0));
    if (r4 > clamp(cl * 1.45, 0.16, 0.96))
        continue;

    int pt = addpoint(0, pos);
    // Favor sliding-capable droplets since dedicated Impact layer handles micro-splashes!
    float sp = pow(r3, lerp(2.2, 1.35, flow_bias));
    float rad = lerp(0.0030, 0.0108, sp) * drop_scale;
    float mass_val = rad * rad * rad * 1000000.0;
    vector init_v = set(0.0, -lerp(0.0, 0.04, flow_bias * r4), 0.0);
    float id_val = lerp(0.15, 1.0, rand(s * 17.3 + 0.5));
    // Strict lifetime <= loop_len - 10 so every particle cleanly dies before next fold!
    float max_a = lerp(float(loop_len) * 0.52, float(loop_len) - 12.0, r4);

    setpointattrib(0, "pscale", pt, rad);
    setpointattrib(0, "base_pscale", pt, rad);
    setpointattrib(0, "mass", pt, mass_val);
    setpointattrib(0, "v", pt, init_v);
    setpointattrib(0, "id_rand", pt, id_val);
    setpointattrib(0, "is_trail", pt, 0);
    setpointattrib(0, "is_wipe", pt, 0);
    setpointattrib(0, "is_filament", pt, 0);
    setpointattrib(0, "age", pt, 0.0);
    setpointattrib(0, "max_age", pt, max_a);
    setpointattrib(0, "born_frame", pt, float(@Frame));
    setpointattrib(0, "slide_accum", pt, 0.0);
    setpointattrib(0, "pid", pt, int(@Frame) * 1000 + i);
}
"""

VEX_FLOW_PHYSICS_STEP = r"""
// Seamless Time-Folded Flow Physics (Run Over: Points, inside Solver SOP)
// Strict lifetime guarantee: every emitted child (wipe, filament, trail bead) dies before
// born_frame + loop_sim_frames - 2 so Frame 63 -> Frame 0 is mathematically seamless!

float dt = 1.0 / 24.0;
int loop_len = chi("loop_sim_frames");
float gravity = chf("gravity");
float friction_mass = chf("friction_threshold");
float wiggle_amp = chf("wiggle_strength");
float coalesce_mult = chf("coalesce_mult");
float wipe_fade_frames = chf("trail_fade_frames");
float filament_life = chf("filament_life");
float filament_scale = chf("filament_scale");
float drop_scale = chf("drop_scale");

f@age += 1.0;

// Hard seamless loop boundary guard: every particle & child must fade out before loop_len - 2
float global_life = @Frame - f@born_frame;
float hard_cap = float(loop_len) - 4.0;
float hard_fade = 1.0 - smooth(hard_cap - 12.0, hard_cap, global_life);
if (global_life >= hard_cap || hard_fade <= 0.01)
{
    removepoint(0, @ptnum);
    return;
}

// 1. Wipe-only fog track markers
if (i@is_wipe == 1)
{
    float lf = f@age / max(wipe_fade_frames, 4.0);
    if (lf >= 1.0 || f@pscale < 0.0012)
    {
        removepoint(0, @ptnum);
        return;
    }
    f@pscale *= lerp(0.992, 0.93, lf) * lerp(0.85, 1.0, hard_fade);
    return;
}

// 2. Thin glistening wet filament behind sliding drops
if (i@is_filament == 1)
{
    float lf = f@age / max(filament_life, 3.0);
    if (lf >= 1.0 || f@pscale < 0.0010)
    {
        removepoint(0, @ptnum);
        return;
    }
    float pinch = 0.86 + 0.14 * sin(@P.y * 210.0 + f@id_rand * 12.0);
    f@pscale *= lerp(0.955, 0.84, lf) * pinch * lerp(0.85, 1.0, hard_fade);
    return;
}

// 3. Shed trail micro-beads
if (i@is_trail == 1)
{
    float remain = 1.0 - f@age / max(f@max_age, 12.0);
    if (remain <= 0.02 || f@pscale < 0.0012)
    {
        removepoint(0, @ptnum);
        return;
    }
    f@pscale *= 0.994 * lerp(0.88, 1.0, hard_fade);
}

// 4. Coalescence & Hydrophilic Branching Track Attraction
float search_r = max(f@pscale * coalesce_mult, 0.014);
int handle = pcopen(0, "P", @P, search_r, 10);
float gained_mass = 0.0;
vector gained_mom = set(0.0, 0.0, 0.0);
int absorbed = 0;

float best_track_dist = 0.036;
vector track_pull = set(0.0, 0.0, 0.0);

while (pciterate(handle))
{
    int opt = -1;
    pcimport(handle, "point.number", opt);
    if (opt == @ptnum || opt < 0) continue;

    vector opos = point(0, "P", opt);
    int owipe = point(0, "is_wipe", opt);
    int ofil = point(0, "is_filament", opt);

    if (owipe == 1)
    {
        float oage = point(0, "age", opt);
        vector diff = opos - @P;
        if (oage > 3.0 && diff.y < -0.004 && diff.y > -0.038 && abs(diff.x) < 0.030)
        {
            float td = length(diff);
            if (td < best_track_dist)
            {
                best_track_dist = td;
                track_pull = set(diff.x, 0.0, 0.0);
            }
        }
        continue;
    }
    if (ofil == 1) continue;

    float omass = point(0, "mass", opt);
    float orad  = point(0, "pscale", opt);
    vector ovel = point(0, "v", opt);

    float dist = length(@P - opos);
    if (dist > (f@pscale + orad) * 0.94)
        continue;

    int i_win = (f@mass > omass) || (abs(f@mass - omass) < 1e-6 && @ptnum > opt);
    if (i_win)
    {
        gained_mass += omass * 0.88;
        gained_mom += ovel * omass * 0.45;
    }
    else
    {
        absorbed = 1;
        break;
    }
}
pcclose(handle);

if (absorbed == 1)
{
    removepoint(0, @ptnum);
    return;
}

if (gained_mass > 0.0)
{
    float max_rad = 0.0112 * drop_scale;
    float max_m = max_rad * max_rad * max_rad * 1000000.0;
    float new_mass = min(f@mass + gained_mass, max_m);
    v@v = (v@v * f@mass + gained_mom) / max(new_mass, 1e-5);
    f@mass = new_mass;
    f@base_pscale = pow(f@mass / 1000000.0, 1.0 / 3.0);
    i@is_trail = 0;
}

// Smooth birth & death envelope for active drops -> zero popping across seamless fold!
if (i@is_trail == 0)
{
    float birth_env = smooth(0.0, 5.0, f@age);
    float death_env = 1.0 - smooth(f@max_age - 14.0, f@max_age, f@age);
    float env = birth_env * death_env * hard_fade;
    if (f@age >= f@max_age || env <= 0.02)
    {
        removepoint(0, @ptnum);
        return;
    }
    f@pscale = max(0.0014, f@base_pscale * env);
}

// 5. Stick-Slip Gravity, Zig-Zag Meander & Continuous Sub-Stepped Trail Emission
vector old_pos = @P;

if (i@is_trail == 0)
{
    float patch_drag = noise(@P * 11.5 + set(3.1, 7.4, 0.0));
    float local_thresh = friction_mass * lerp(0.45, 1.75, patch_drag);
    float cur_spd = length(v@v);

    if (f@mass > local_thresh || cur_spd > 0.010)
    {
        float excess = max(0.0, f@mass - local_thresh * 0.42);
        float acc_y = -gravity * clamp(excess * 1.20, 0.14, 2.0);

        float n1 = (noise(@P * 9.5 + set(11.3, 4.2, 0.0)) - 0.5) * 2.0;
        float n2 = (noise(@P * 24.0 + set(2.7, 19.1, 0.0)) - 0.5) * 2.0;
        float n3 = (noise(@P * 52.0 + set(7.9, 1.3, 0.0)) - 0.5) * 2.0;
        float lat = (n1 * 0.55 + n2 * 0.30 + n3 * 0.15) * wiggle_amp * gravity * 1.50;
        lat += track_pull.x * 30.0 * gravity;

        v@v += set(lat, acc_y, 0.0) * dt;
        float drag = lerp(0.76, 0.90, clamp(f@mass / (local_thresh * 2.3), 0.0, 1.0));
        v@v *= drag;
        v@v.y = min(v@v.y, -0.004);
        v@v.x = clamp(v@v.x, -abs(v@v.y) * 1.1, abs(v@v.y) * 1.1);

        vector step_vec = v@v * dt;
        float step_dist = length(step_vec);

        if (step_dist > 0.0005 && hard_fade > 0.25)
        {
            f@slide_accum += step_dist;
            int substeps = clamp(int(ceil(step_dist / max(f@pscale * 0.45, 0.0018))), 1, 6);
            for (int k = 0; k < substeps; k++)
            {
                float fk = float(k) / float(substeps);
                vector spos = old_pos + step_vec * fk;

                // Wipe track inherits parent's born_frame so it ALWAYS dies cleanly before loop wrap!
                int wpt = addpoint(0, spos);
                float w_rad = f@pscale * 0.95;
                setpointattrib(0, "pscale", wpt, w_rad);
                setpointattrib(0, "is_wipe", wpt, 1);
                setpointattrib(0, "is_trail", wpt, 0);
                setpointattrib(0, "is_filament", wpt, 0);
                setpointattrib(0, "age", wpt, 0.0);
                setpointattrib(0, "born_frame", wpt, f@born_frame);
                setpointattrib(0, "id_rand", wpt, f@id_rand);
                setpointattrib(0, "pid", wpt, -1);

                if (filament_scale > 0.05)
                {
                    int fpt = addpoint(0, spos);
                    float f_rad = clamp(f@pscale * filament_scale, 0.0022, 0.0052);
                    setpointattrib(0, "pscale", fpt, f_rad);
                    setpointattrib(0, "is_wipe", fpt, 0);
                    setpointattrib(0, "is_trail", fpt, 0);
                    setpointattrib(0, "is_filament", fpt, 1);
                    setpointattrib(0, "age", fpt, 0.0);
                    setpointattrib(0, "born_frame", fpt, f@born_frame);
                    setpointattrib(0, "id_rand", fpt, f@id_rand);
                    setpointattrib(0, "pid", fpt, -1);
                }
            }

            float r_int = rand(@ptnum * 7.3 + @Frame);
            float shed_interval = f@pscale * lerp(2.8, 6.0, r_int);
            if (f@slide_accum > shed_interval && f@mass > local_thresh * 0.35)
            {
                f@slide_accum = 0.0;
                float r_s = rand(@ptnum * 13.1 + @Frame * 0.7);
                float shed_rad = clamp(f@pscale * lerp(0.26, 0.46, r_s), 0.0016, 0.0040);
                float shed_mass = shed_rad * shed_rad * shed_rad * 1000000.0;
                f@mass = max(0.015, f@mass - shed_mass * 0.40);
                f@base_pscale = pow(f@mass / 1000000.0, 1.0 / 3.0);

                float r_jx = rand(@Frame + @ptnum);
                vector tpos = old_pos + set((r_jx - 0.5) * f@pscale * 0.25, 0.0, 0.0);
                int tpt = addpoint(0, tpos);
                vector zero_v = set(0.0, 0.0, 0.0);
                float r_ma = rand(@ptnum * 3.9 + @Frame);
                float t_max_age = lerp(24.0, 58.0, r_ma);
                setpointattrib(0, "pscale", tpt, shed_rad);
                setpointattrib(0, "base_pscale", tpt, shed_rad);
                setpointattrib(0, "mass", tpt, shed_mass);
                setpointattrib(0, "v", tpt, zero_v);
                setpointattrib(0, "is_trail", tpt, 1);
                setpointattrib(0, "is_wipe", tpt, 0);
                setpointattrib(0, "is_filament", tpt, 0);
                setpointattrib(0, "age", tpt, 0.0);
                setpointattrib(0, "max_age", tpt, t_max_age);
                setpointattrib(0, "born_frame", tpt, f@born_frame);
                setpointattrib(0, "id_rand", tpt, f@id_rand);
                setpointattrib(0, "pid", tpt, -1);
            }
        }
        else if (f@mass < local_thresh * 0.70)
        {
            v@v = set(0.0, 0.0, 0.0);
        }
    }
    else
    {
        v@v = set(0.0, 0.0, 0.0);
    }
}

// 6. Advance & Seamless Periodic X/Y Wrapping
@P += v@v * dt;
@P.z = 0.0;
if (@P.x > 0.5)  @P.x -= 1.0;
if (@P.x < -0.5) @P.x += 1.0;
if (@P.y < -0.5) { @P.y += 1.0; v@v *= 0.84; }
if (@P.y > 0.5)  @P.y -= 1.0;
"""

VEX_TILE_BORDERS = r"""
float margin = 0.045;
vector p = @P;
int near_l = (p.x < -0.5 + margin);
int near_r = (p.x >  0.5 - margin);
int near_b = (p.y < -0.5 + margin);
int near_t = (p.y >  0.5 - margin);

float ox[]; push(ox, 0.0);
if (near_l) push(ox,  1.0);
if (near_r) push(ox, -1.0);

float oy[]; push(oy, 0.0);
if (near_b) push(oy,  1.0);
if (near_t) push(oy, -1.0);

for (int ix = 0; ix < len(ox); ix++)
{
    for (int iy = 0; iy < len(oy); iy++)
    {
        if (ix == 0 && iy == 0) continue;
        int np = addpoint(0, p + set(ox[ix], oy[iy], 0.0));
        setpointattrib(0, "pscale", np, f@pscale);
        setpointattrib(0, "v", np, v@v);
        setpointattrib(0, "id_rand", np, f@id_rand);
        setpointattrib(0, "is_trail", np, i@is_trail);
        setpointattrib(0, "is_wipe", np, i@is_wipe);
        setpointattrib(0, "is_filament", np, i@is_filament);
    }
}
"""

VEX_SHAPE_FLOW_DROPS = r"""
float spd = length(v@v);
if (i@is_wipe == 0)
{
    if (i@is_filament == 1)
    {
        @P.z = f@pscale * 0.14;
    }
    else
    {
        @P.z = f@pscale * 0.24;
        if (spd <= 0.012 && f@pscale > 0.0032)
        {
            float ang = rand(f@id_rand * 31.7 + 1.3) * 6.2831853;
            vector off = set(cos(ang), sin(ang) * 0.7 - 0.22, 0.0) * f@pscale * 0.28;
            int sub = addpoint(0, @P + off);
            float sub_r = f@pscale * lerp(0.66, 0.84, rand(f@id_rand * 17.3));
            setpointattrib(0, "pscale", sub, sub_r);
            setpointattrib(0, "v", sub, v@v);
            setpointattrib(0, "id_rand", sub, f@id_rand);
        }
        else if (spd > 0.012)
        {
            vector dir = normalize(v@v);
            int tail1 = addpoint(0, @P - dir * f@pscale * 0.55);
            float t1r = f@pscale * 0.74;
            setpointattrib(0, "pscale", tail1, t1r);
            setpointattrib(0, "v", tail1, v@v);
            setpointattrib(0, "id_rand", tail1, f@id_rand);
        }
    }
}
"""

VEX_BAKE_FLOW_PACKED_RGBA = r"""
// Single-Texture Packed RGBA Baker for Flow Texture2DArray:
// R = Tangent Normal Nx (0.5 = flat)
// G = Tangent Normal Ny (0.5 = flat)
// B = Soft Feathered WipeMask (0..1, eliminates harsh dark grey bars!)
// A = Crisp Water Droplet & Rivulet Height / Alpha (0 = dry, 0.06..1.0 = liquid dome)

float n_strength = chf("normal_strength");
float max_z = 0.022;
vector p = set(@P.x, @P.y, max_z);

int hit = 0;
float d = 1.0;

for (int step = 0; step < 20; step++)
{
    d = volumesample(1, 0, p);
    if (d <= 0.00018)
    {
        hit = 1;
        break;
    }
    p.z -= max(d * 0.90, 0.0003);
    if (p.z <= 0.00008)
        break;
}

float out_nx = 0.5;
float out_ny = 0.5;
float out_a  = 0.0;

if (hit == 1 && p.z > 0.00008)
{
    vector grad = volumegradient(1, 0, p);
    float glen = length(grad);
    vector N = (glen > 1e-6) ? (grad / glen) : set(0.0, 0.0, 1.0);
    N.x *= n_strength;
    N.y *= n_strength;
    N.z = max(N.z, 0.08);
    N = normalize(N);

    out_nx = clamp(N.x * 0.5 + 0.5, 0.0, 1.0);
    out_ny = clamp(N.y * 0.5 + 0.5, 0.0, 1.0);

    float edge_aa = smooth(0.00008, 0.00085, p.z);
    float dome_h  = clamp(p.z / 0.011, 0.0, 1.0);
    // Reserve [0.0..0.06] for clean anti-aliased edge, [0.06..1.0] for height thickness!
    out_a = edge_aa * lerp(0.18, 1.0, dome_h);
}

// Soft feathered fog-wipe track in B channel
float wd = volumesample(2, 0, set(@P.x, @P.y, 0.0008));
float wipe_soft = 1.0 - smooth(-0.0022, 0.0058, wd);
float out_b = max(smooth(0.02, 0.14, out_a), wipe_soft);

p@bake_rgba = set(out_nx, out_ny, out_b, out_a);
v@Cd = set(out_nx, out_ny, out_a);
"""


# ============================================================================
# PART 2: VEX Kernels for High-Speed Macro Single-Drop Impact Splash Sheet
# 4 Distinct Impact Styles x 16 Frames = 8x8 Atlas (64 Frames Total!)
# Packed RGBA:
#   R = Tangent Normal Nx
#   G = Tangent Normal Ny
#   B = Transient Splash Crown / Shockwave Ripple Energy (peaks frames 0..5, decays to 0!)
#   A = Main Droplet + Satellite Micro-Beads Height / Alpha
# ============================================================================

VEX_IMPACT_MACRO_POINTS = r"""
// Generates crisp, high-speed macro photography VDB particles for 1 single raindrop impact at (0,0,0)
// inside [-0.5, 0.5]^2 across 16 frames (local_f = 0..15) and 4 distinct organic styles (variant = 0..3).
// ZERO puffy donut blobs — crisp thin capillary splash jets -> tiny detached pinhead micro-beads -> glossy recoil drop!
// Run Over: Detail

int variant = chi("variant");   // 0..3
int lf = chi("local_frame");    // 0..15
float t = float(lf) / 15.0;     // 0.0 .. 1.0
float seed = float(variant) * 43.7 + 17.3;

// 4 realistic impact archetypes (varying splash energy, grazing angle & satellite pinhead count)
int num_sats = (variant == 0) ? 4 : ((variant == 1) ? 5 : ((variant == 2) ? 6 : 3));
float energy = (variant == 2) ? 1.12 : ((variant == 3) ? 0.85 : 1.0);
vector graze_dir = (variant == 1) ? normalize(set(0.32, -0.95, 0.0)) : set(0.0, -1.0, 0.0);

// 1. Main Droplet Body:
//    f=0..3: fast organic liquid impact spread (flattens crisply on glass)
//    f=4..7: rapid elastic surface-tension recoil back into a tight, glossy organic drop!
//    f=8..15: crisp settled drop with tiny natural downward gravity sag
float expand_env = smooth(0.0, 0.12, t) * (1.0 - smooth(0.20, 0.44, t));
float settle_env = smooth(0.28, 0.56, t);
float wobble = exp(-t * 6.0) * sin(t * 26.0) * smooth(0.05, 0.18, t);

// Golden-mean realistic central drop radius (~21-27% of tile, readable at 2-3m, never puffy!)
float core_r = (0.105 * energy) * (0.52 + 0.48 * smooth(0.0, 0.08, t));
core_r *= (1.0 + 0.44 * expand_env + 0.13 * wobble);
float core_z = lerp(0.022, 0.064, settle_env) * (1.0 - 0.40 * expand_env - 0.14 * wobble);
float sag_y = -0.022 * smooth(0.38, 1.0, t);

// Subtle organic pinned outline (1 main core + 4 tight micro-lobes -> clean realistic glass raindrop)
int c0 = addpoint(0, set(0.0, sag_y, core_z * 0.42));
setpointattrib(0, "pscale", c0, core_r * 0.86);
setpointattrib(0, "splash_energy", c0, expand_env * 0.45);

for (int k = 0; k < 4; k++)
{
    float ang = (float(k) / 4.0) * 6.2831853 + rand(seed + k * 7.1) * 0.72;
    float r_jit = lerp(0.22, 0.36, rand(seed + k * 13.3 + 1.0));
    float lobe_spread = core_r * r_jit * (1.0 + 0.42 * expand_env);
    vector lpos = set(cos(ang), sin(ang), 0.0) * lobe_spread;
    lpos.y += sag_y;
    lpos += graze_dir * (0.015 * settle_env);
    lpos.z = core_z * lerp(0.24, 0.40, settle_env);

    int lp = addpoint(0, lpos);
    float lr = core_r * lerp(0.46, 0.64, rand(seed + k * 19.7));
    setpointattrib(0, "pscale", lp, lr);
    setpointattrib(0, "splash_energy", lp, expand_env * 0.55);
}

// 2. Crisp Mip-Safe Irregular Splash Jets & Micro-Spray (frames 1..5 -> readable real rain slapping SOLID GLASS, ZERO puddle rings!)
float jet_env = smooth(0.02, 0.09, t) * (1.0 - smooth(0.22, 0.44, t));
if (jet_env > 0.03)
{
    int num_jets = 7 + variant * 2;
    for (int j = 0; j < num_jets; j++)
    {
        float ja = (float(j) / float(num_jets)) * 6.2831853 + (rand(seed + j * 11.7) - 0.5) * 0.62;
        if (variant == 1) ja = lerp(ja, atan2(graze_dir.y, graze_dir.x), 0.38);
        // Strong per-ray reach variance -> organic asymmetric liquid fingers, NEVER a geometric circle!
        float ray_len_rand = pow(rand(seed + j * 17.9), 0.80);
        float max_reach = lerp(0.15, 0.34, ray_len_rand) * energy;
        float tip_dist = lerp(core_r * 0.82, max_reach, smooth(0.02, 0.30, t));

        // 4 slender tapered beads along each organic liquid ray (crisp at 2-3m distance!)
        for (int seg = 0; seg < 4; seg++)
        {
            float fs = float(seg + 1) / 4.0;
            float seg_d = lerp(core_r * 0.65, tip_dist, fs);
            float a_curl = ja + (rand(seed + j * 23.1 + seg * 3.7) - 0.5) * 0.14 * fs;
            vector jpos = set(cos(a_curl), sin(a_curl), 0.0) * seg_d;
            jpos.z = lerp(0.020, 0.010, fs) * jet_env;
            float jrad = lerp(0.024, 0.012, fs) * jet_env * lerp(0.78, 1.28, rand(seed + j * 5.3 + seg));

            int jp = addpoint(0, jpos);
            setpointattrib(0, "pscale", jp, jrad);
            setpointattrib(0, "splash_energy", jp, jet_env * lerp(0.65, 1.0, fs));
        }
    }
}

// 3. Crisp Readable Satellite Micro-Droplets (detach at f=1..5, then cling as sharp crystal beads f=6..15!)
float fly_prog = smooth(0.04, 0.34, t);
float sat_appear = smooth(0.03, 0.12, t);
if (sat_appear > 0.01)
{
    for (int s = 0; s < num_sats; s++)
    {
        float sa = (float(s) / float(num_sats)) * 6.2831853 + (rand(seed + s * 29.3) - 0.5) * 0.92;
        if (variant == 1) sa = lerp(sa, atan2(graze_dir.y, graze_dir.x), 0.40);
        float target_dist = lerp(0.20, 0.38, rand(seed + s * 41.7)) * energy;
        float cur_dist = lerp(core_r * 0.95, target_dist, sqrt(fly_prog));

        vector spos = set(cos(sa), sin(sa), 0.0) * cur_dist;
        // Crisp jewel-like satellite beads that stay sharp past mipmapping!
        float srad = lerp(0.017, 0.034, pow(rand(seed + s * 53.1), 1.35)) * sat_appear;
        spos.z = srad * 0.48;

        int sp = addpoint(0, spos);
        setpointattrib(0, "pscale", sp, srad);
        setpointattrib(0, "splash_energy", sp, jet_env * 0.85);
    }

    // 4 extra crisp micro-droplets around impact perimeter for lively organic splatter
    for (int m = 0; m < 4; m++)
    {
        float ma = rand(seed + m * 71.3 + 4.1) * 6.2831853;
        float md = lerp(0.16, 0.34, rand(seed + m * 83.7)) * energy;
        float cur_md = lerp(core_r * 0.9, md, sqrt(fly_prog));
        vector mpos = set(cos(ma), sin(ma), 0.0) * cur_md;
        float mrad = lerp(0.012, 0.020, rand(seed + m * 97.1)) * sat_appear;
        mpos.z = mrad * 0.48;
        int mp = addpoint(0, mpos);
        setpointattrib(0, "pscale", mp, mrad);
        setpointattrib(0, "splash_energy", mp, jet_env * 0.72);
    }
}
"""

VEX_BAKE_IMPACT_PACKED_RGBA = r"""
// Orthographic Macro VDB Raymarch Baker for Crisp Impact Splash Sheet
// Input 0: Baking Grid [-0.5, 0.5]^2
// Input 1: Impact VDB SDF (volume 0)
// Input 2: Impact Source Points (for splash_energy lookup)
// Packed RGBA:
//   R = Tangent Normal Nx (0.5 = flat)
//   G = Tangent Normal Ny (0.5 = flat)
//   B = Crisp Liquid Splash Rim / Capillary Wave Energy (0 when settled! ZERO fat cloudy ring!)
//   A = Crisp Droplet + Satellite Pinhead Height / Alpha (0 = dry glass)

int lf = chi("local_frame");
float t = float(lf) / 15.0;
float n_strength = chf("normal_strength");

float max_z = 0.16;
vector p = set(@P.x, @P.y, max_z);

int hit = 0;
float d = 1.0;

for (int step = 0; step < 32; step++)
{
    d = volumesample(1, 0, p);
    if (d <= 0.0003)
    {
        hit = 1;
        break;
    }
    p.z -= max(d * 0.88, 0.0008);
    if (p.z <= 0.0003)
        break;
}

float out_nx = 0.5;
float out_ny = 0.5;
float out_b  = 0.0;
float out_a  = 0.0;

// Clean circular safety border fade at r = 0.42..0.48 so arbitrary 0..360 deg UV rotation NEVER clips!
float rad_from_center = length(set(@P.x, @P.y, 0.0));
float border_safe = 1.0 - smooth(0.42, 0.48, rad_from_center);

// Pure 3D VDB liquid splash ONLY (ZERO fake geometric puddle rings on solid glass!)
if (hit == 1 && p.z > 0.0003 && border_safe > 0.01)
{
    vector grad = volumegradient(1, 0, p);
    float glen = length(grad);
    vector N = (glen > 1e-6) ? (grad / glen) : set(0.0, 0.0, 1.0);
    N.x *= n_strength;
    N.y *= n_strength;
    N.z = max(N.z, 0.08);
    N = normalize(N);

    out_nx = clamp(N.x * 0.5 + 0.5, 0.0, 1.0);
    out_ny = clamp(N.y * 0.5 + 0.5, 0.0, 1.0);

    float edge_aa = smooth(0.0003, 0.0032, p.z) * border_safe;
    float dome_h = clamp(p.z / 0.052, 0.0, 1.0);
    out_a = edge_aa * lerp(0.22, 1.0, dome_h);

    // Put ONLY sharp outer-rim splash crest energy in B (0 when settled, purely on real splash rays!)
    float rim_slope = clamp(length(set(N.x, N.y, 0.0)), 0.0, 1.0);
    int np = nearpoint(2, set(@P.x, @P.y, 0.0));
    float se = (np >= 0) ? point(2, "splash_energy", np) : 0.0;
    out_b = clamp(se * edge_aa * smooth(0.12, 0.60, rim_slope), 0.0, 1.0);
}

p@bake_rgba = set(out_nx, out_ny, out_b, out_a);
v@Cd = set(out_nx, out_ny, out_b);
"""


# ============================================================================
# Houdini 22 Network Builders (Flow Baker + Impact Baker)
# ============================================================================

def _create_wrangle(parent, name, run_over, snippet, inputs=()):
    w = parent.createNode("attribwrangle", name)
    w.parm("class").set(run_over)
    w.parm("snippet").set(snippet.strip())
    for idx, src in enumerate(inputs):
        if src is not None:
            w.setInput(idx, src)
    return w


def build_v3_flow_baker():
    obj = hou.node("/obj")
    old = obj.node(FLOW_NODE_NAME)
    if old is not None:
        old.destroy()

    geo = obj.createNode("geo", FLOW_NODE_NAME)
    for c in geo.children():
        c.destroy()

    # Control Parameters
    ptg = geo.parmTemplateGroup()
    folder = hou.FolderParmTemplate("v3_flow_ctrl", "V3 Seamless Flow Baker")
    folder.addParmTemplate(hou.StringParmTemplate("output_dir", "Output Root", 1, default_value=(DEFAULT_V3_OUT,)))
    folder.addParmTemplate(hou.IntParmTemplate("loop_sim_frames", "Loop Sim Frames", 1, default_value=(128,), min=32, max=256))
    folder.addParmTemplate(hou.IntParmTemplate("frame_step", "Frame Step", 1, default_value=(2,), min=1, max=4))
    folder.addParmTemplate(hou.IntParmTemplate("frame_res", "4K Frame Res", 1, default_value=(512,), min=128, max=512))
    folder.addParmTemplate(hou.FloatParmTemplate("spawn_rate", "Spawn Rate", 1, default_value=(4.0,), min=0.2, max=30.0))
    folder.addParmTemplate(hou.FloatParmTemplate("flow_bias", "Flow Bias", 1, default_value=(0.5,), min=0.0, max=1.0))
    folder.addParmTemplate(hou.FloatParmTemplate("drop_scale", "Drop Scale", 1, default_value=(1.05,), min=0.4, max=2.0))
    folder.addParmTemplate(hou.FloatParmTemplate("gravity", "Gravity", 1, default_value=(1.15,), min=0.1, max=5.0))
    folder.addParmTemplate(hou.FloatParmTemplate("friction_threshold", "Friction Mass", 1, default_value=(0.45,), min=0.05, max=3.0))
    folder.addParmTemplate(hou.FloatParmTemplate("wiggle_strength", "Wiggle", 1, default_value=(1.65,), min=0.0, max=4.0))
    folder.addParmTemplate(hou.FloatParmTemplate("coalesce_mult", "Coalesce Mult", 1, default_value=(2.15,), min=1.0, max=4.0))
    folder.addParmTemplate(hou.FloatParmTemplate("trail_fade_frames", "Wipe Fade Frames", 1, default_value=(32.0,), min=6.0, max=90.0))
    folder.addParmTemplate(hou.FloatParmTemplate("filament_life", "Filament Life", 1, default_value=(18.0,), min=4.0, max=45.0))
    folder.addParmTemplate(hou.FloatParmTemplate("filament_scale", "Filament Width", 1, default_value=(0.55,), min=0.0, max=1.0))
    folder.addParmTemplate(hou.FloatParmTemplate("vdb_voxel", "VDB Voxel", 1, default_value=(0.0017,), min=0.001, max=0.005))
    folder.addParmTemplate(hou.FloatParmTemplate("normal_strength", "Normal Strength", 1, default_value=(1.30,), min=0.2, max=3.0))
    folder.addParmTemplate(hou.FloatParmTemplate("seed", "Seed", 1, default_value=(100.0,), min=0.0, max=9999.0))
    ptg.insertBefore(ptg.entries()[0], folder)
    geo.setParmTemplateGroup(ptg)

    # Empty initial point cloud (all drops spawn cleanly inside [1..loop_sim_frames] for exact seamless folding!)
    empty_src = geo.createNode("null", "EMPTY_START")

    solver = geo.createNode("solver", "flow_solver")
    solver.setInput(0, empty_src)
    s_net = solver.node("d/s")
    prev_frame = (
        s_net.node("Prev_Frame")
        or s_net.node("prev_frame")
        or next((c for c in s_net.children() if "prev" in c.name().lower()), None)
    )
    out_solver = (
        s_net.node("OUT")
        or s_net.node("output0")
        or next((c for c in s_net.children() if c.type().name() == "output"), None)
    )

    spawn_w = _create_wrangle(s_net, "spawn_loop_window", 0, VEX_FLOW_SPAWN_WINDOW, (prev_frame,))
    for pname, is_int in [("loop_sim_frames", True), ("spawn_rate", False), ("seed", False), ("drop_scale", False), ("flow_bias", False)]:
        tpl = hou.IntParmTemplate(pname, pname, 1) if is_int else hou.FloatParmTemplate(pname, pname, 1)
        spawn_w.addSpareParmTuple(tpl)
        spawn_w.parm(pname).setExpression('ch("../../../../{}")'.format(pname))

    phys_w = _create_wrangle(s_net, "step_seamless_physics", 2, VEX_FLOW_PHYSICS_STEP, (spawn_w,))
    for pname, is_int in [
        ("loop_sim_frames", True), ("gravity", False), ("friction_threshold", False),
        ("wiggle_strength", False), ("coalesce_mult", False), ("trail_fade_frames", False),
        ("filament_life", False), ("filament_scale", False), ("drop_scale", False),
    ]:
        tpl = hou.IntParmTemplate(pname, pname, 1) if is_int else hou.FloatParmTemplate(pname, pname, 1)
        phys_w.addSpareParmTuple(tpl)
        phys_w.parm(pname).setExpression('ch("../../../../{}")'.format(pname))

    if out_solver is not None:
        out_solver.setInput(0, phys_w)
    phys_w.setDisplayFlag(True)
    phys_w.setRenderFlag(True)
    s_net.layoutChildren()

    # Stash node fed by our seamless time-fold merger during baking (zero solver thrashing!)
    stash_folded = geo.createNode("stash", "STASH_FOLDED_POINTS")
    stash_folded.setInput(0, solver)

    tile_w = _create_wrangle(geo, "tile_borders", 2, VEX_TILE_BORDERS, (stash_folded,))

    # Water Droplets + Wet Filaments VDB
    split_drops = geo.createNode("blast", "keep_water")
    split_drops.setInput(0, tile_w)
    split_drops.parm("group").set("@is_wipe=1")
    split_drops.parm("grouptype").set(3)

    shape_w = _create_wrangle(geo, "shape_drops", 2, VEX_SHAPE_FLOW_DROPS, (split_drops,))
    vdb_drops = geo.createNode("vdbfromparticles", "vdb_water")
    vdb_drops.setInput(0, shape_w)
    vdb_drops.parm("voxelsize").setExpression('ch("../vdb_voxel")')
    if vdb_drops.parm("usepscale") is not None:
        vdb_drops.parm("usepscale").set(1)
    smooth_drops = geo.createNode("vdbsmoothsdf", "smooth_water")
    smooth_drops.setInput(0, vdb_drops)
    if smooth_drops.parm("iterations") is not None:
        smooth_drops.parm("iterations").set(1)
    out_drop_vdb = geo.createNode("null", "OUT_DROP_VDB")
    out_drop_vdb.setInput(0, smooth_drops)

    # Soft Fog-Wipe Track VDB
    split_wipe = geo.createNode("blast", "keep_wipe")
    split_wipe.setInput(0, tile_w)
    split_wipe.parm("group").set("@is_wipe=1")
    split_wipe.parm("grouptype").set(3)
    split_wipe.parm("negate").set(1)

    vdb_wipe = geo.createNode("vdbfromparticles", "vdb_wipe")
    vdb_wipe.setInput(0, split_wipe)
    vdb_wipe.parm("voxelsize").setExpression('ch("../vdb_voxel") * 1.65')
    if vdb_wipe.parm("usepscale") is not None:
        vdb_wipe.parm("usepscale").set(1)
    smooth_wipe = geo.createNode("vdbsmoothsdf", "smooth_wipe")
    smooth_wipe.setInput(0, vdb_wipe)
    if smooth_wipe.parm("iterations") is not None:
        smooth_wipe.parm("iterations").set(2)
    out_wipe_vdb = geo.createNode("null", "OUT_WIPE_VDB")
    out_wipe_vdb.setInput(0, smooth_wipe)

    # Bake Grid
    bake_grid = geo.createNode("grid", "bake_grid")
    bake_grid.parm("orient").set("xy")
    bake_grid.parm("sizex").set(1.0)
    bake_grid.parm("sizey").set(1.0)
    bake_grid.parm("rows").setExpression('ch("../frame_res")')
    bake_grid.parm("cols").setExpression('ch("../frame_res")')

    bake_w = _create_wrangle(geo, "bake_packed_rgba", 2, VEX_BAKE_FLOW_PACKED_RGBA, (bake_grid, out_drop_vdb, out_wipe_vdb))
    bake_w.addSpareParmTuple(hou.FloatParmTemplate("normal_strength", "Normal Strength", 1))
    bake_w.parm("normal_strength").setExpression('ch("../normal_strength")')

    out_bake = geo.createNode("null", "OUT_BAKE_GRID")
    out_bake.setInput(0, bake_w)
    out_bake.setDisplayFlag(True)
    out_bake.setRenderFlag(True)
    geo.layoutChildren()
    return geo


def build_v3_impact_baker():
    obj = hou.node("/obj")
    old = obj.node(IMPACT_NODE_NAME)
    if old is not None:
        old.destroy()

    geo = obj.createNode("geo", IMPACT_NODE_NAME)
    for c in geo.children():
        c.destroy()
    geo.parm("tx").set(1.5)

    ptg = geo.parmTemplateGroup()
    folder = hou.FolderParmTemplate("v3_imp_ctrl", "V3 Macro Impact Splash Baker")
    folder.addParmTemplate(hou.StringParmTemplate("output_dir", "Output Root", 1, default_value=(DEFAULT_V3_OUT,)))
    folder.addParmTemplate(hou.IntParmTemplate("variant", "Impact Variant (0..3)", 1, default_value=(0,), min=0, max=3))
    folder.addParmTemplate(hou.IntParmTemplate("local_frame", "Impact Frame (0..15)", 1, default_value=(2,), min=0, max=15))
    folder.addParmTemplate(hou.IntParmTemplate("frame_res", "4K Frame Res", 1, default_value=(512,), min=128, max=512))
    folder.addParmTemplate(hou.FloatParmTemplate("vdb_voxel", "Macro VDB Voxel", 1, default_value=(0.0028,), min=0.0015, max=0.015))
    folder.addParmTemplate(hou.FloatParmTemplate("normal_strength", "Normal Strength", 1, default_value=(1.40,), min=0.2, max=3.0))
    ptg.insertBefore(ptg.entries()[0], folder)
    geo.setParmTemplateGroup(ptg)

    pts_w = _create_wrangle(geo, "gen_impact_particles", 0, VEX_IMPACT_MACRO_POINTS)
    for pname in ["variant", "local_frame"]:
        pts_w.addSpareParmTuple(hou.IntParmTemplate(pname, pname, 1))
        pts_w.parm(pname).setExpression('ch("../{}")'.format(pname))

    vdb_imp = geo.createNode("vdbfromparticles", "vdb_impact")
    vdb_imp.setInput(0, pts_w)
    vdb_imp.parm("voxelsize").setExpression('ch("../vdb_voxel")')
    if vdb_imp.parm("usepscale") is not None:
        vdb_imp.parm("usepscale").set(1)
    if vdb_imp.parm("halfbandvoxels") is not None:
        vdb_imp.parm("halfbandvoxels").set(3.0)

    smooth_imp = geo.createNode("vdbsmoothsdf", "smooth_impact")
    smooth_imp.setInput(0, vdb_imp)
    if smooth_imp.parm("iterations") is not None:
        smooth_imp.parm("iterations").set(1)

    bake_grid = geo.createNode("grid", "impact_bake_grid")
    bake_grid.parm("orient").set("xy")
    bake_grid.parm("sizex").set(1.0)
    bake_grid.parm("sizey").set(1.0)
    bake_grid.parm("rows").setExpression('ch("../frame_res")')
    bake_grid.parm("cols").setExpression('ch("../frame_res")')

    bake_w = _create_wrangle(geo, "bake_impact_rgba", 2, VEX_BAKE_IMPACT_PACKED_RGBA, (bake_grid, smooth_imp, pts_w))
    bake_w.addSpareParmTuple(hou.IntParmTemplate("local_frame", "Local Frame", 1))
    bake_w.addSpareParmTuple(hou.FloatParmTemplate("normal_strength", "Normal Strength", 1))
    bake_w.parm("local_frame").setExpression('ch("../local_frame")')
    bake_w.parm("normal_strength").setExpression('ch("../normal_strength")')

    out_bake = geo.createNode("null", "OUT_IMPACT_BAKE")
    out_bake.setInput(0, bake_w)
    out_bake.setDisplayFlag(True)
    out_bake.setRenderFlag(True)
    geo.layoutChildren()
    return geo


# ============================================================================
# Baking Functions (Exports BOTH 4K and Normal-Safe 2K Simultaneously!)
# ============================================================================

def _extract_moving_particles(geo_obj):
    """Extract (P_xy, pscale, v_xy, pid) for active main droplets from a frozen Houdini Geometry."""
    n_pts = len(geo_obj.points())
    if n_pts == 0:
        return (
            np.zeros((0, 2), dtype=np.float32),
            np.zeros((0,), dtype=np.float32),
            np.zeros((0, 2), dtype=np.float32),
            np.zeros((0,), dtype=np.int32),
        )
    p_all = np.frombuffer(geo_obj.pointFloatAttribValuesAsString("P"), dtype=np.float32).reshape((-1, 3))
    pscale_all = np.frombuffer(geo_obj.pointFloatAttribValuesAsString("pscale"), dtype=np.float32)
    v_all = np.frombuffer(geo_obj.pointFloatAttribValuesAsString("v"), dtype=np.float32).reshape((-1, 3))
    is_wipe = np.frombuffer(geo_obj.pointIntAttribValuesAsString("is_wipe"), dtype=np.int32)
    is_trail = np.frombuffer(geo_obj.pointIntAttribValuesAsString("is_trail"), dtype=np.int32)
    is_fil = np.frombuffer(geo_obj.pointIntAttribValuesAsString("is_filament"), dtype=np.int32)
    pid_all = np.frombuffer(geo_obj.pointIntAttribValuesAsString("pid"), dtype=np.int32)

    active = (is_wipe == 0) & (is_trail == 0) & (is_fil == 0) & (pid_all >= 0)
    return p_all[active, :2], pscale_all[active], v_all[active, :2], pid_all[active]


def _rasterize_swept_motion_frame(
    g_now_a, g_now_b, g_next_a, g_next_b, step, res_mv=MOTION_FRAME_RES, max_mv=MAX_MOTION_UV
):
    """
    Rasterizes exact per-frame forward UV displacement (dx, dy) along each moving droplet's
    periodic swept capsule [P_now, P_next] with constant-velocity morphological padding so
    droplets translate rigidly across frame gaps at ultra-slow speeds (zero ghosting, zero smear).
    Encoding:
      R = round(128 + (dx / max_mv) * 127)  -> 128 decodes to exact 0.0!
      G = round(128 + (dy / max_mv) * 127)  -> 128 decodes to exact 0.0!
      B = 255 inside moving capsule, 0 on stationary glass/beads (compression jitter guard!)
      A = 255
    """
    mv_dx = np.zeros((res_mv, res_mv), dtype=np.float32)
    mv_dy = np.zeros((res_mv, res_mv), dtype=np.float32)
    mv_mask = np.zeros((res_mv, res_mv), dtype=np.float32)

    # Match fold halves independently (a -> next_a, b -> next_b) so pids never collide across folds!
    pairs = [(g_now_a, g_next_a), (g_now_b, g_next_b)]
    records = []  # (speed_sq, px, py, pscale, dx, dy)
    max_abs_disp = 0.0

    for g_now, g_next in pairs:
        if g_now is None:
            continue
        p_now, rad_now, v_now, pid_now = _extract_moving_particles(g_now)
        if len(pid_now) == 0:
            continue

        next_lookup = {}
        if g_next is not None:
            p_next, _, _, pid_next = _extract_moving_particles(g_next)
            for idx_n in range(len(pid_next)):
                next_lookup[int(pid_next[idx_n])] = (float(p_next[idx_n, 0]), float(p_next[idx_n, 1]))

        dt_out = float(step) / 24.0
        for idx in range(len(pid_now)):
            pid = int(pid_now[idx])
            px = float(p_now[idx, 0])
            py = float(p_now[idx, 1])
            pr = float(rad_now[idx])
            if pid in next_lookup:
                nx, ny = next_lookup[pid]
                dx = nx - px
                dy = ny - py
                # Unwrap periodic [-0.5, +0.5] tile jump
                dx -= round(dx)
                dy -= round(dy)
            else:
                dx = float(v_now[idx, 0]) * dt_out
                dy = float(v_now[idx, 1]) * dt_out

            spd2 = dx * dx + dy * dy
            if spd2 > 1.6e-7:  # > 0.0004 tile units/frame
                max_abs_disp = max(max_abs_disp, abs(dx), abs(dy))
                records.append((spd2, px, py, pr, dx, dy))

    # Paint slowest first, fastest dominant heads last so fast main drops take priority
    records.sort(key=lambda item: item[0])

    # Precompute pixel center coordinates in [-0.5, +0.5]^2 matching Unity UV orientation
    # Row 0 = top (y = +0.5), Row res_mv-1 = bottom (y = -0.5)
    coords_x = (np.arange(res_mv, dtype=np.float32) + 0.5) / float(res_mv) - 0.5
    coords_y = 0.5 - (np.arange(res_mv, dtype=np.float32) + 0.5) / float(res_mv)

    for _, px, py, pr, dx, dy in records:
        # Constant-velocity padded swept capsule covering head + teardrop tail + bilinear ring
        # Sized cleanly inside the coalescence-cleared zone (2.1*pr) so nearby stationary beads stay untouched!
        cap_r = max(pr * 1.60, 0.013)
        tail_back = pr * 0.75
        seg_len = float(np.hypot(dx, dy))
        ux = dx / max(seg_len, 1e-6)
        uy = dy / max(seg_len, 1e-6)

        ax = px - ux * tail_back
        ay = py - uy * tail_back
        bx = px + dx
        by = py + dy
        abx = bx - ax
        aby = by - ay
        ab_len2 = max(abx * abx + aby * aby, 1e-9)

        # Evaluate across periodic shifts (-1, 0, +1) only if capsule reaches near border
        min_x = min(ax, bx) - cap_r
        max_x = max(ax, bx) + cap_r
        min_y = min(ay, by) - cap_r
        max_y = max(ay, by) + cap_r

        ox_list = [0.0]
        if min_x < -0.5:
            ox_list.append(1.0)
        if max_x > 0.5:
            ox_list.append(-1.0)
        oy_list = [0.0]
        if min_y < -0.5:
            oy_list.append(1.0)
        if max_y > 0.5:
            oy_list.append(-1.0)

        r2 = cap_r * cap_r
        for ox in ox_list:
            for oy in oy_list:
                sax = ax + ox
                say = ay + oy
                sbx = bx + ox
                sby = by + oy

                x0 = max(0, int(np.floor((min(sax, sbx) - cap_r + 0.5) * res_mv)))
                x1 = min(res_mv, int(np.ceil((max(sax, sbx) + cap_r + 0.5) * res_mv)) + 1)
                y0 = max(0, int(np.floor((0.5 - (max(say, sby) + cap_r)) * res_mv)))
                y1 = min(res_mv, int(np.ceil((0.5 - (min(say, sby) - cap_r)) * res_mv)) + 1)
                if x0 >= x1 or y0 >= y1:
                    continue

                gx = coords_x[x0:x1][None, :]
                gy = coords_y[y0:y1][:, None]
                apx = gx - sax
                apy = gy - say
                proj = np.clip((apx * abx + apy * aby) / ab_len2, 0.0, 1.0)
                dist2 = (apx - abx * proj) ** 2 + (apy - aby * proj) ** 2
                hit = dist2 <= r2
                if np.any(hit):
                    sub_dx = mv_dx[y0:y1, x0:x1]
                    sub_dy = mv_dy[y0:y1, x0:x1]
                    sub_m = mv_mask[y0:y1, x0:x1]
                    sub_dx[hit] = dx
                    sub_dy[hit] = dy
                    sub_m[hit] = 1.0

    # Zero-bias 8-bit encoding: 128 == exact 0.0!
    out_u8 = np.empty((res_mv, res_mv, 4), dtype=np.uint8)
    out_u8[:, :, 0] = np.clip(np.rint(128.0 + (mv_dx / max_mv) * 127.0), 1, 255).astype(np.uint8)
    out_u8[:, :, 1] = np.clip(np.rint(128.0 + (mv_dy / max_mv) * 127.0), 1, 255).astype(np.uint8)
    out_u8[:, :, 2] = np.clip(np.rint(mv_mask * 255.0), 0, 255).astype(np.uint8)
    out_u8[:, :, 3] = 255
    return out_u8, max_abs_disp


def bake_seamless_flow_layer(geo, layer_name, params_dict):
    """
    Runs Solver SOP linearly once from sim frame 1..256, caches all point clouds in RAM,
    then merges sim[1 + 2k] + sim[129 + 2k] for k=0..63 -> 100% bit-for-bit seamless loop!
    Writes 4K (4096x4096), 2K (2048x2048) packed RGBA PNGs AND 1K (1024x1024) exact ground-truth
    Optical Flow Motion Vector PNG simultaneously!
    """
    for k, v in params_dict.items():
        if geo.parm(k) is not None:
            geo.parm(k).set(v)

    out_root = hou.text.expandString(geo.parm("output_dir").evalAsString()).strip()
    loop_len = geo.parm("loop_sim_frames").evalAsInt()  # 128
    step = geo.parm("frame_step").evalAsInt()           # 2
    res4k = geo.parm("frame_res").evalAsInt()           # 512 -> 4096x4096
    res_mv = MOTION_FRAME_RES                           # 128 -> 1024x1024
    cols = 8
    rows = 8
    total_frames = cols * rows
    assert loop_len == total_frames * step, "loop_sim_frames must equal 64 * frame_step"

    solver = geo.node("flow_solver")
    stash = geo.node("STASH_FOLDED_POINTS")
    bake_sop = geo.node("OUT_BAKE_GRID")

    # 1. Reset DOP cache & cook solver strictly forward ONCE (frames 1 .. 2*loop_len)
    dop = solver.node("d")
    if dop is not None and dop.parm("resimulate") is not None:
        dop.parm("resimulate").pressButton()

    sim_cache = {}
    saved_frame = hou.frame()
    try:
        for f in range(1, loop_len * 2 + 1):
            hou.setFrame(f)
            g = solver.geometry()
            # Keep only frames needed for output k=0..63 (odd frames when step=2)
            if (f - 1) % step == 0:
                sim_cache[f] = g.freeze()

        # 2. Fold sim_cache[1 + 2k] + sim_cache[1 + loop_len + 2k] -> VDB -> Packed RGBA 4K Atlas + 1K Motion Atlas!
        atlas_f32 = np.zeros((rows * res4k, cols * res4k, 4), dtype=np.float32)
        motion_u8 = np.zeros((rows * res_mv, cols * res_mv, 4), dtype=np.uint8)
        ix = None
        iy = None
        cov_drop = 0.0
        cov_wipe = 0.0
        peak_motion_uv = 0.0

        tier_max_mv = FLOW_TIER_MAX_MOTION_UV.get(layer_name, MAX_MOTION_UV)
        for k in range(total_frames):
            fa = 1 + k * step
            fb = 1 + loop_len + k * step

            # Next frame indices for exact forward motion vector (frame 63 wraps seamlessly to frame 0!)
            next_a = fa + step
            next_b = fb + step if (k + 1) < total_frames else None

            g_now_a = sim_cache.get(fa)
            g_now_b = sim_cache.get(fb)
            g_next_a = sim_cache.get(next_a)
            g_next_b = sim_cache.get(next_b) if next_b is not None else None

            merged = hou.Geometry()
            if g_now_a is not None:
                merged.merge(g_now_a)
            if g_now_b is not None:
                merged.merge(g_now_b)

            stash.parm("stash").set(merged)
            g_bake = bake_sop.geometry()

            if ix is None:
                p_buf = np.frombuffer(g_bake.pointFloatAttribValuesAsString("P"), dtype=np.float32).reshape((-1, 3))
                ix = np.clip(np.rint((p_buf[:, 0] + 0.5) * (res4k - 1)).astype(np.int32), 0, res4k - 1)
                iy = np.clip(np.rint((0.5 - p_buf[:, 1]) * (res4k - 1)).astype(np.int32), 0, res4k - 1)

            rgba_buf = np.frombuffer(g_bake.pointFloatAttribValuesAsString("bake_rgba"), dtype=np.float32).reshape((-1, 4))
            cov_drop += float((rgba_buf[:, 3] > 0.06).mean())
            cov_wipe += float((rgba_buf[:, 2] > 0.12).mean())

            frame_f32 = np.empty((res4k, res4k, 4), dtype=np.float32)
            frame_f32[iy, ix] = rgba_buf

            c = k % cols
            r = k // cols
            atlas_f32[r * res4k:(r + 1) * res4k, c * res4k:(c + 1) * res4k, :] = frame_f32

            mv_frame, frame_peak = _rasterize_swept_motion_frame(
                g_now_a, g_now_b, g_next_a, g_next_b, step, res_mv=res_mv, max_mv=tier_max_mv
            )
            peak_motion_uv = max(peak_motion_uv, frame_peak)
            motion_u8[r * res_mv:(r + 1) * res_mv, c * res_mv:(c + 1) * res_mv, :] = mv_frame

        # Verify exact loop continuity between Frame 63 (r=7,c=7) and Frame 0 (r=0,c=0)
        f0 = atlas_f32[0:res4k, 0:res4k, 3]
        f1 = atlas_f32[0:res4k, res4k:2 * res4k, 3]
        f63 = atlas_f32[7 * res4k:8 * res4k, 7 * res4k:8 * res4k, 3]
        diff_0_1 = float(np.abs(f0 - f1).mean())
        diff_63_0 = float(np.abs(f63 - f0).mean())

        # Save 4K (4096), 2K (2048), AND 1K Motion Vector slice simultaneously
        path_4k = os.path.join(out_root, "4K", layer_name + "_4K.png")
        path_2k = os.path.join(out_root, "2K", layer_name + "_2K.png")
        path_mv = os.path.join(out_root, "Motion", layer_name + "_MV1K.png")
        write_png_rgba(path_4k, f32_to_u8_rgba(atlas_f32))
        atlas_2k = downsample_packed_rgba_2x(atlas_f32)
        write_png_rgba(path_2k, f32_to_u8_rgba(atlas_2k))
        write_png_rgba(path_mv, motion_u8)

        return {
            "layer": layer_name,
            "path_4k": path_4k,
            "path_2k": path_2k,
            "path_mv": path_mv,
            "avg_drop_cov": round(cov_drop / total_frames, 4),
            "avg_wipe_cov": round(cov_wipe / total_frames, 4),
            "peak_motion_uv": round(peak_motion_uv, 5),
            "diff_f0_f1": round(diff_0_1, 5),
            "diff_f63_f0": round(diff_63_0, 5),
        }
    finally:
        hou.setFrame(saved_frame)


def bake_macro_impact_atlas(geo):
    """
    Bakes 4 distinct macro impact splash styles x 16 frames = 8x8 (64 frames)
    into BOTH 4K (4096x4096, 512px/drop!) and 2K (2048x2048, 256px/drop!) packed RGBA PNGs.
    """
    out_root = hou.text.expandString(geo.parm("output_dir").evalAsString()).strip()
    res4k = geo.parm("frame_res").evalAsInt()  # 512
    cols = 8
    rows = 8
    bake_sop = geo.node("OUT_IMPACT_BAKE")

    atlas_f32 = np.zeros((rows * res4k, cols * res4k, 4), dtype=np.float32)
    ix = None
    iy = None

    for variant in range(4):
        geo.parm("variant").set(variant)
        for lf in range(16):
            geo.parm("local_frame").set(lf)
            g_bake = bake_sop.geometry()

            if ix is None:
                p_buf = np.frombuffer(g_bake.pointFloatAttribValuesAsString("P"), dtype=np.float32).reshape((-1, 3))
                ix = np.clip(np.rint((p_buf[:, 0] + 0.5) * (res4k - 1)).astype(np.int32), 0, res4k - 1)
                iy = np.clip(np.rint((0.5 - p_buf[:, 1]) * (res4k - 1)).astype(np.int32), 0, res4k - 1)

            rgba_buf = np.frombuffer(g_bake.pointFloatAttribValuesAsString("bake_rgba"), dtype=np.float32).reshape((-1, 4))
            frame_f32 = np.empty((res4k, res4k, 4), dtype=np.float32)
            frame_f32[iy, ix] = rgba_buf

            idx = variant * 16 + lf
            c = idx % cols
            r = idx // cols
            atlas_f32[r * res4k:(r + 1) * res4k, c * res4k:(c + 1) * res4k, :] = frame_f32

    path_4k = os.path.join(out_root, "4K", "Tex_ImpactSplash_4K.png")
    path_2k = os.path.join(out_root, "2K", "Tex_ImpactSplash_2K.png")
    write_png_rgba(path_4k, f32_to_u8_rgba(atlas_f32))
    write_png_rgba(path_2k, f32_to_u8_rgba(downsample_packed_rgba_2x(atlas_f32)))

    return {
        "layer": "Tex_ImpactSplash",
        "path_4k": path_4k,
        "path_2k": path_2k,
        "max_splash_B": round(float(atlas_f32[:, :, 2].max()), 4),
        "max_alpha_A": round(float(atlas_f32[:, :, 3].max()), 4),
    }


def build_all_v3_setups():
    flow_geo = build_v3_flow_baker()
    imp_geo = build_v3_impact_baker()
    return flow_geo, imp_geo


# Curated 5-Tier Seamless Flow Presets (mapping seamlessly across Unity 0..10 level slider!)
FIVE_FLOW_TIERS = [
    ("Tex_Flow_L1_Drizzle", {
        "spawn_rate": 1.6, "flow_bias": 0.25, "drop_scale": 0.98, "gravity": 0.65,
        "friction_threshold": 0.52, "wiggle_strength": 1.35, "coalesce_mult": 2.1,
        "trail_fade_frames": 28.0, "filament_life": 12.0, "filament_scale": 0.42,
        "vdb_voxel": 0.0018, "normal_strength": 1.25, "seed": 111.0
    }),
    ("Tex_Flow_L2_LightRain", {
        "spawn_rate": 2.8, "flow_bias": 0.40, "drop_scale": 1.04, "gravity": 0.90,
        "friction_threshold": 0.42, "wiggle_strength": 1.55, "coalesce_mult": 2.15,
        "trail_fade_frames": 32.0, "filament_life": 16.0, "filament_scale": 0.50,
        "vdb_voxel": 0.0018, "normal_strength": 1.28, "seed": 222.0
    }),
    ("Tex_Flow_L3_MediumRain", {
        "spawn_rate": 4.4, "flow_bias": 0.58, "drop_scale": 1.08, "gravity": 1.18,
        "friction_threshold": 0.34, "wiggle_strength": 1.75, "coalesce_mult": 2.20,
        "trail_fade_frames": 34.0, "filament_life": 20.0, "filament_scale": 0.56,
        "vdb_voxel": 0.0018, "normal_strength": 1.32, "seed": 333.0
    }),
    ("Tex_Flow_L4_HeavyRain", {
        "spawn_rate": 6.6, "flow_bias": 0.76, "drop_scale": 1.12, "gravity": 1.48,
        "friction_threshold": 0.26, "wiggle_strength": 1.92, "coalesce_mult": 2.25,
        "trail_fade_frames": 30.0, "filament_life": 22.0, "filament_scale": 0.62,
        "vdb_voxel": 0.0018, "normal_strength": 1.35, "seed": 444.0
    }),
    ("Tex_Flow_L5_StormTorrent", {
        "spawn_rate": 9.2, "flow_bias": 0.92, "drop_scale": 1.18, "gravity": 1.85,
        "friction_threshold": 0.20, "wiggle_strength": 2.15, "coalesce_mult": 2.30,
        "trail_fade_frames": 26.0, "filament_life": 24.0, "filament_scale": 0.66,
        "vdb_voxel": 0.0018, "normal_strength": 1.38, "seed": 555.0
    }),
]


def pack_native_unity_2darray_sheets(out_root=DEFAULT_V3_OUT, remove_individual_slices=False):
    """
    Combines the 5 baked seamless flow PNG slices into Unity 2022.3 native Texture2DArray
    Flipbook PNG sheets (raster scan: left-to-right, top-to-bottom):
      - 2K: Tex_FlowRainArray_2K.png -> 1 col x 5 rows = 2048 x 10240 (0 wasted slices!)
      - 4K: Tex_FlowRainArray_4K.png -> 3 cols x 2 rows = 12288 x 8192 (both dims <= 16384!)
    Using Unity's native TextureImporterShape.Texture2DArray eliminates 200+ MB YAML .asset bloat,
    sets isReadable=false automatically (50% less VRChat RAM+VRAM), and auto-compresses
    BC7 for PC and ASTC for Quest!
    """
    from PIL import Image
    Image.MAX_IMAGE_PIXELS = None

    tier_names = [t[0] for t in FIVE_FLOW_TIERS]
    results = {}

    # 2K: 1 col x 5 rows (2048 x 10240)
    dir_2k = os.path.join(out_root, "2K")
    paths_2k = [os.path.join(dir_2k, n + "_2K.png") for n in tier_names]
    if all(os.path.exists(p) for p in paths_2k):
        slices = [np.array(Image.open(p).convert("RGBA"), dtype=np.uint8) for p in paths_2k]
        h, w, _ = slices[0].shape
        sheet_2k = np.concatenate(slices, axis=0)  # (5*h, w, 4) -> 1 col x 5 rows
        out_2k = os.path.join(dir_2k, "Tex_FlowRainArray_2K.png")
        Image.fromarray(sheet_2k, mode="RGBA").save(out_2k, optimize=False, compress_level=6)
        results["2K"] = {
            "path": out_2k, "size": f"{sheet_2k.shape[1]}x{sheet_2k.shape[0]}",
            "grid": "1x5", "mb": round(os.path.getsize(out_2k) / (1024 * 1024), 2)
        }
        if remove_individual_slices:
            for p in paths_2k:
                os.remove(p)
                if os.path.exists(p + ".meta"):
                    os.remove(p + ".meta")

    # 4K: 3 cols x 2 rows (12288 x 8192) -> stays cleanly <= 16384 max texture dimension!
    dir_4k = os.path.join(out_root, "4K")
    paths_4k = [os.path.join(dir_4k, n + "_4K.png") for n in tier_names]
    if all(os.path.exists(p) for p in paths_4k):
        s0 = np.array(Image.open(paths_4k[0]).convert("RGBA"), dtype=np.uint8)
        h, w, _ = s0.shape
        # Neutral dry glass fill (Nx=0.5, Ny=0.5, Wipe=0, Alpha=0) for unused 6th cell -> compresses to ~10 KB!
        sheet_4k = np.zeros((2 * h, 3 * w, 4), dtype=np.uint8)
        sheet_4k[:, :, 0] = 128
        sheet_4k[:, :, 1] = 128
        coords = [(0, 0), (0, 1), (0, 2), (1, 0), (1, 1)]
        for idx, p in enumerate(paths_4k):
            arr = s0 if idx == 0 else np.array(Image.open(p).convert("RGBA"), dtype=np.uint8)
            r, c = coords[idx]
            sheet_4k[r * h:(r + 1) * h, c * w:(c + 1) * w, :] = arr
        out_4k = os.path.join(dir_4k, "Tex_FlowRainArray_4K.png")
        Image.fromarray(sheet_4k, mode="RGBA").save(out_4k, optimize=False, compress_level=6)
        results["4K"] = {
            "path": out_4k, "size": f"{sheet_4k.shape[1]}x{sheet_4k.shape[0]}",
            "grid": "3x2", "mb": round(os.path.getsize(out_4k) / (1024 * 1024), 2)
        }
        if remove_individual_slices:
            for p in paths_4k:
                os.remove(p)
                if os.path.exists(p + ".meta"):
                    os.remove(p + ".meta")

    # 1K Optical Flow Motion Vector Array: 1 col x 5 rows (1024 x 5120) — shared by BOTH 2K & 4K packs!
    dir_mv = os.path.join(out_root, "Motion")
    paths_mv = [os.path.join(dir_mv, n + "_MV1K.png") for n in tier_names]
    if all(os.path.exists(p) for p in paths_mv):
        mv_slices = [np.array(Image.open(p).convert("RGBA"), dtype=np.uint8) for p in paths_mv]
        sheet_mv = np.concatenate(mv_slices, axis=0)  # (5*1024, 1024, 4) -> 1 col x 5 rows
        out_mv = os.path.join(out_root, "Tex_FlowMotionArray_1K.png")
        Image.fromarray(sheet_mv, mode="RGBA").save(out_mv, optimize=False, compress_level=6)
        results["Motion1K"] = {
            "path": out_mv, "size": f"{sheet_mv.shape[1]}x{sheet_mv.shape[0]}",
            "grid": "1x5", "mb": round(os.path.getsize(out_mv) / (1024 * 1024), 2)
        }
        if remove_individual_slices:
            for p in paths_mv:
                os.remove(p)
            if os.path.isdir(dir_mv) and not os.listdir(dir_mv):
                os.rmdir(dir_mv)

    return results


if __name__ == "__main__":
    build_all_v3_setups()
