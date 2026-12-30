// VivaPaper temalari. Her tema tek bir piksel golgelendirici; hepsi bu proje icin yazildi.
cbuffer P : register(b0)
{
    float2 R; float T; float Hue;
    float2 M; float2 TS;
    float Fx; float Motion; float Fit; float Yog; // Yog: kar, yagmur ve kor yogunlugu, 0-1; ayardan ScenePlayer.Level hesaplar
};
Texture2D Tex : register(t0);
SamplerState Smp : register(s0);

float4 vs(uint i : SV_VertexID) : SV_Position { return float4(i == 2 ? 3 : -1, i == 1 ? 3 : -1, 0, 1); }

#define TAU 6.2831853
#define ss smoothstep

float2 uv(float4 p) { float2 q = (p.xy * 2 - R) / R.y; return float2(q.x, -q.y); }
float h11(float n) { return frac(sin(n * 127.1) * 43758.5453); }
float h21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float2 h22(float2 p) { float n = h21(p); return float2(n, h21(p + n + 17.3)); }
float vn(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(h21(i), h21(i + float2(1, 0)), f.x), lerp(h21(i + float2(0, 1)), h21(i + 1), f.x), f.y);
}
static const float2x2 Rot = float2x2(.8, -.6, .6, .8);
float fbm(float2 p, int o)
{
    float a = .5, s = 0;
    [unroll] for (int i = 0; i < o; i++) { s += a * vn(p); p = mul(Rot, p) * 2.03 + 11.7; a *= .5; }
    return s;
}
float2 turn(float2 p, float a) { float s = sin(a), c = cos(a); return float2(p.x * c - p.y * s, p.x * s + p.y * c); }
float box(float2 p, float2 b) { float2 d = abs(p) - b; return length(max(d, 0)) + min(max(d.x, d.y), 0); }

float stars(float2 p, float dens)
{
    float2 g = floor(p), f = frac(p) - .5, r = h22(g);
    float s = h21(g + 3.7), d = length(f - (r - .5) * .7);
    float b = saturate((s - 1 + dens) / dens);
    return step(1 - dens, s) * (.12 + .88 * b * b * b) * ss(.075, 0, d) * (.75 + .25 * sin(T * (.6 + r.x * 2) + r.y * TAU));
}

float4 fin(float3 c, float4 sp)
{
    c = max(c, 0);
    c = lerp(c, 1 - exp(-c * 1.35), .75);
    float s = sin(Hue), k = cos(Hue);
    const float3 g = .57735;
    c = c * k + cross(g, c) * s + g * dot(g, c) * (1 - k);
    float2 q = sp.xy / R - .5;
    c *= 1 - .55 * dot(q, q);
    c += (h21(sp.xy + frac(T) * 61) - .5) / 160; // renk gecislerinde bantlasma olmasin
    return float4(saturate(c), 1);
}

// ------------------------------------------------------------------ efektler

// Hucrelerin ne kadari dolu: orta = yarida, cok = en yogunda. Kaydirinca taneler tek tek eklenir, yerleri oynamaz
float dolu(float orta, float cok) { return Yog < .5 ? orta * 2 * Yog : lerp(orta, cok, Yog * 2 - 1); }
// Yarinin ustunde ayni katmanlardan bir takim daha cizilir, dolulugu sifirdan baslar
float fazla(float cok) { return (Yog * 2 - 1) * cok; }

float kar(float2 p)
{
    float s = 0;
    [loop] for (int k = 0; k < (Yog > .5 ? 10 : 5); k++)
    {
        float j = k < 5 ? k : k - 5, z = 4 + j * 3.6;
        float2 q = p * z + float2(k * 5.3 + sin(T * .35 + k) * .5 - M.x * .5, T * (.75 + .12 * j + (k < 5 ? 0 : .09)) + k * 3.1);
        float2 g = floor(q), f = frac(q) - .5, r = h22(g + k * 19);
        float rad = .035 + .05 * r.x;
        float d = length(f - (r - .5) * float2(.54, .68) - float2(sin(T * .8 + r.y * TAU) * .08, 0)); // tane hucresinden tasip kesilmesin
        s += ss(rad * 1.6, rad * .2, d) * (.9 - j * .13) * step(1 - (k < 5 ? dolu(.65, 1) : fazla(1)), h21(g + 7.7));
    }
    return s;
}

float yagmur(float2 p)
{
    float s = 0;
    [loop] for (int k = 0; k < (Yog > .5 ? 6 : 3); k++)
    {
        float j = k < 3 ? k : k - 3;
        float2 q = float2(p.x + p.y * .08, p.y) * float2(26 + j * 16, 1.5 + j * .5) + (k < 3 ? 0 : float2(.5, 0));
        q.y += T * (3.6 + j + (k < 3 ? 0 : .5)) + h11(floor(q.x) + k * 31) * 17;
        float2 g = floor(q), f = frac(q);
        float on = step(1 - (k < 3 ? dolu(.38, .85) : fazla(.85)), h21(g + k * 13));
        s += on * ss(.12, 0, abs(f.x - .5)) * ss(0, .25, f.y) * ss(.75, .25, f.y) * (.34 - j * .07);
    }
    return s;
}

float3 kor(float2 p)
{
    float3 c = 0;
    [loop] for (int k = 0; k < (Yog > .5 ? 8 : 4); k++)
    {
        float j = k < 4 ? k : k - 4, z = 2.6 + j * 1.7;
        float2 q = p * z + float2(k * 9.1 + sin(T * .3 + k * 2) * .4, -T * (.35 + .1 * j + (k < 4 ? 0 : .05)));
        float2 g = floor(q), f = frac(q) - .5, r = h22(g + k * 23);
        float d = length(f - (r - .5) * .7 - .1 * float2(sin(T * 1.3 + r.x * TAU), cos(T * 1.1 + r.y * TAU)));
        float fl = .6 + .4 * sin(T * (3 + 3 * r.x) + r.y * TAU);
        c += step(1 - (k < 4 ? dolu(.5, .9) : fazla(.9)), h21(g + 2.2)) * fl * (float3(1, .8, .5) * ss(.035, 0, d) + float3(1, .35, .08) * .010 / (d * d * 16 + .02) * ss(.45, .1, d));
    }
    return c;
}

// ------------------------------------------------------------------ fotograf ve gif

float4 foto(float4 sp : SV_Position) : SV_Target
{
    float2 u = sp.xy / R - .5;
    float k = (R.x / R.y) / (TS.x / TS.y);
    float2 s = Fit > 1.5 ? 1 : Fit > .5 ? (k > 1 ? float2(k, 1) : float2(1, 1 / k)) : (k > 1 ? float2(1, 1 / k) : float2(k, 1));
    float z = 1; float2 o = 0;
    if (Motion > 1.5) { z = 1.07; o = M * float2(-.031, .031); }
    else if (Motion > .5)
    {
        z = 1.07 - .05 * cos(T * TAU / 48);
        o = (z - 1) * .4 / z * float2(sin(T * TAU / 62), sin(T * TAU / 41));
    }
    float2 t = (u / z - o) * s;
    float3 c = Tex.SampleLevel(Smp, t + .5, 0).rgb * (all(abs(t) <= .5));
    if (Fx > .5)
    {
        float2 p = uv(sp);
        if (Fx < 1.5) c += kar(p) * .85;
        else if (Fx < 2.5) c = c * .9 + yagmur(p) * float3(.75, .85, 1);
        else c += kor(p);
    }
    return float4(saturate(c), 1);
}

// Videonun ustune cizilir: renk eklenir, alttaki kare alfayla carpilir. Sonuc fotograftakiyle ayni
float4 efekt(float4 sp : SV_Position) : SV_Target
{
    float2 p = uv(sp);
    if (Fx < 1.5) return float4(kar(p).xxx * .85, 1);
    if (Fx < 2.5) return float4(yagmur(p) * float3(.75, .85, 1), .9);
    return float4(kor(p), 1);
}

// ------------------------------------------------------------------ 1. neon ufuk

float ridge(float x, float s) { return vn(float2(x * 1.9 + s, s)) * .58 + vn(float2(x * 4.7 + s, s + 4)) * .28 + vn(float2(x * 11 + s, 9)) * .1; }

float4 neon(float4 sp : SV_Position) : SV_Target
{
    float2 p = uv(sp);
    float hz = -.17 - M.y * .015, y = p.y - hz, px = 2 / R.y;
    float3 c = lerp(float3(1, .30, .50), float3(.33, .06, .46), ss(0, .5, y));
    c = lerp(c, float3(.035, .012, .13), ss(.25, 1.05, y));
    c += stars(p * 13 + M * .12, .3) * ss(.2, .75, y) * 1.3;

    float2 sc = float2(M.x * -.02, hz + .37);
    float d = length(p - sc) - .48;
    float3 sun = lerp(float3(1, .10, .52), float3(1, .86, .30), ss(hz + .05, hz + .8, p.y));
    float w = saturate(.60 - y * 1.12);
    float band = frac(y * 11.5 + T * .10);
    float mask = w <= 0 ? 1 : ss(w - .05, w + .05, band) * ss(1, .95, band);
    c += sun * .62 * exp(-max(d, 0) * 4.4) * ss(-.02, .1, y);
    c = lerp(c, sun * 1.5, ss(px, -px, d) * mask);

    [unroll] for (int k = 0; k < 2; k++)
    {
        float x = p.x + M.x * -.035 * (k + 1), open = ss(.12 + .14 * k, 1.25, abs(x));
        float t = y - (.035 + (.62 - .2 * k) * ridge(x * (1.2 + .5 * k), 3 + k * 7.) * open);
        float3 body = lerp(float3(.30, .05, .34), float3(.06, .015, .14), .35 + k * .65);
        c = lerp(c, body * (1 + .9 * ss(.25, 0, y)), ss(px, -px, t));
        c += (k == 0 ? float3(1, .25, .75) : float3(.2, .85, 1)) * exp(-abs(t) * 95) * (.4 + .4 * k) * open;
    }

    float gy = max(hz - p.y, 1e-3), z = .40 / gy;
    float2 g = float2((p.x + M.x * -.06) * z * 1.35, z + T * 1.1), fw = fwidth(g);
    float2 l = 1 - ss(0, 1, (abs(frac(g - .5) - .5) - .012) / max(fw * 1.2, .004));
    l *= saturate(.55 / fw);
    float grid = max(l.x, l.y);
    float3 fl = float3(.05, .008, .12) + float3(.55, .08, .40) * exp(-gy * 5);
    fl += sun * float3(1, .5, .9) * .55 * exp(-abs(p.x - sc.x) * 2.6) * exp(-gy * 1.3) * (.65 + .35 * vn(float2(p.x * 3, z * 5 + T * 5)));
    fl += lerp(float3(.15, .75, 1), float3(1, .2, .85), ss(.75, .05, gy)) * grid * (.35 + 1.15 * exp(-z * .10));
    c = y < 0 ? fl : c;
    c += float3(1, .45, .8) * exp(-abs(y) * 42) * .75;
    return fin(c, sp);
}

// ------------------------------------------------------------------ 2. kara delik

float vnp(float2 p, float per) // y ekseninde kendini tekrarlayan gurultu, disk dikis izi gostermesin
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    float y0 = i.y - per * floor(i.y / per), y1 = i.y + 1 - per * floor((i.y + 1) / per);
    return lerp(lerp(h21(float2(i.x, y0)), h21(float2(i.x + 1, y0)), f.x), lerp(h21(float2(i.x, y1)), h21(float2(i.x + 1, y1)), f.x), f.y);
}
float gas(float r, float a, float t)
{
    float w = 5.2 / pow(r, 1.5), u = (a + t * w) / TAU;
    return .50 * vnp(float2(r * 2.2, u * 6), 6) + .30 * vnp(float2(r * 5.5 + 7, u * 13), 13) + .20 * vnp(float2(r * 13 + 3, u * 23), 23);
}

float4 delik(float4 sp : SV_Position) : SV_Target
{
    float2 p = uv(sp);
    p.x -= .22;
    float an = T * .02 - M.x * .35, el = .17 + M.y * .10 + .03 * sin(T * .06);
    float3 ro = float3(sin(an) * cos(el), sin(el), cos(an) * cos(el)) * 13;
    float3 f = normalize(-ro), r = normalize(cross(float3(.22, 1, 0), f)), u = cross(f, r);
    float3 v = normalize(f * 1.75 + p.x * r + p.y * u), x = ro, L = cross(x, v);
    float h2 = dot(L, L), a = 1, hit = 0;
    float3 c = 0;
    float ta = frac(T / 36), tb = frac(T / 36 + .5), mixT = abs(ta * 2 - 1);

    [loop] for (int k = 0; k < 120; k++)
    {
        float r2 = dot(x, x), rr = sqrt(r2);
        if (rr < 1.02) { hit = 1; break; }
        if (rr > 15 && dot(x, v) > 0) break;
        float dt = rr > 10 ? .30 * (rr - 8.5) : .065 * rr;
        v += -1.5 * h2 * x / (r2 * r2 * rr) * dt;
        float3 nx = x + v * dt;
        if (nx.y * x.y < 0)
        {
            float3 d = lerp(x, nx, x.y / (x.y - nx.y));
            float q = length(d.xz);
            if (q > 2.5 && q < 9.5)
            {
                float ang = atan2(d.z, d.x);
                float n = lerp(gas(q, ang, ta * 36 - 18), gas(q, ang, tb * 36 - 18), mixT);
                float edge = ss(2.5, 3.1, q) * ss(9.5, 5.5, q);
                float dens = edge * saturate(.12 + 1.5 * ss(.28, .78, n));
                float hot = pow(2.6 / q, 1.7);
                float3 dir = normalize(float3(-d.z, 0, d.x));
                float dop = 1 + .62 * dot(dir, -normalize(v)) * sqrt(2.6 / q);
                float3 col = lerp(float3(1, .30, .06), float3(1, .82, .62), saturate(hot * 1.15 * dop - .1));
                c += a * col * dens * (.25 + 3.2 * hot) * dop * dop * dop;
                a *= 1 - dens * .72;
            }
        }
        x = nx;
    }
    if (hit < .5)
    {
        v = normalize(v);
        float2 s = float2(atan2(v.z, v.x) * 5, asin(clamp(v.y, -1, 1)) * 5.5);
        float3 sky = stars(s * 5, .22) * float3(.9, .95, 1.1) + stars(s * 11 + 40, .16) * .55;
        float n = fbm(s * .8 + 3, 4);
        sky += float3(.16, .06, .20) * ss(.42, .85, n) + float3(.03, .07, .15) * ss(.4, .8, fbm(s * .6 + 20, 3));
        c += a * sky;
    }
    return fin(c, sp);
}

// ------------------------------------------------------------------ 3. kuzey isiklari

float4 kutup(float4 sp : SV_Position) : SV_Target
{
    float2 p = uv(sp), q = p;
    float hz = -.42, px = 2 / R.y, wet = 0;
    if (p.y < hz)
    {
        float dep = hz - p.y;
        q.y = hz + dep * 1.02;
        q.x += (vn(float2(p.x * 5, dep * 46 - T * .7)) - .5) * .055 * (.25 + dep * 2.2);
        q.y += (vn(float2(p.x * 3 + 9, dep * 60 + T * .5)) - .5) * .05 * dep;
        wet = 1;
    }
    float h = q.y - hz;
    float3 c = lerp(float3(.03, .10, .15), float3(.008, .014, .055), ss(0, 1.1, h));
    float3 au = 0;
    [unroll] for (int k = 0; k < 4; k++)
    {
        float x = q.x * (.75 + .22 * k) + k * 3.7 + M.x * .03 * (k + 1), t = T * .045 * (1 + k * .25);
        float wob = fbm(float2(x * .75 + t, k * 5.1 + t * .7), 3) - .44;
        float y = h - (.42 + k * .13 + wob * .95);
        [branch] if (y <= -.26) continue; // perdenin alti bos
        float ray = vn(float2(x * 9 + wob * 14 + t * 5, k * 9)) * .6 + vn(float2(x * 27 + wob * 30 - t * 7, 3 + k)) * .4;
        float i = ss(-.26, .06, y) * exp(-max(y, 0) * (2.3 + k * .5)) * (.22 + 1.6 * ray * ray) * ss(.15, .75, vn(float2(x * .8 - t * 2, k + 20)));
        float3 col = lerp(float3(.10, 1, .48), float3(.45, .18, 1), ss(.05, .60, y));
        au += (col * i + float3(1, .25, .55) * exp(-abs(y) * 38) * i * .35) * (1.35 - .22 * k);
    }
    c += stars(q * 14, .34) * (1 - saturate(dot(au, .5))) * ss(.12, .5, h) + stars(q * 27 + 9, .2) * .4 * ss(.12, .5, h);
    c += au;
    [branch] if (h < .56) [unroll] for (int m = 0; m < 3; m++) // en yuksek dag .53
    {
        float x = q.x * (.9 + m * .5) + m * 11.3 + M.x * -.02 * (m + 1);
        float top = (.34 - m * .105) * (.35 + 1.25 * ridge(x * .8, 5 + m * 3.)), t = h - top;
        float snow = ss(.30, .75, vn(float2(x * 13 + h * 16, h * 30 + m * 7)) * .55 + vn(float2(x * 47 - h * 40, h * 70)) * .45 + (h - top) * 1.6 + .20);
        float3 body = lerp(float3(.018, .045, .065), float3(.10, .20, .24) + au * .10, snow * (1 - m * .42)) * (1 - m * .28);
        c = lerp(c, body, ss(px, -px, t));
    }
    float2 tr = float2(q.x * 21 + 3, 0); // on sirada cam agaclari
    float id = floor(tr.x), fx = abs(frac(tr.x) - .5), th = .050 + .100 * h11(id) + .05 * vn(float2(q.x * 3, 1));
    float tree = step(h, th * (1 - fx * 2.1) - .012 * abs(sin(h * 190)) * fx * 4) * step(.12, h11(id + 9));
    c = lerp(c, float3(.004, .012, .018), saturate(tree + ss(.022, .016, h)));
    if (wet > .5) c = c * lerp(.72, .42, saturate((hz - p.y) * 1.6)) + float3(.004, .012, .02);
    c += float3(.05, .22, .18) * exp(-abs(p.y - hz) * 26) * .55;
    return fin(c * 1.12, sp);
}

// ------------------------------------------------------------------ 4. yagmurlu cam

float3 sehirIsik(float2 p, float b)
{
    float3 c = lerp(float3(.13, .07, .15), float3(.012, .02, .055), ss(-.5, .8, p.y));
    c += float3(.42, .16, .07) * exp(-abs(p.y + .32) * 3.2) * .55;
    [unroll] for (int k = 0; k < 4; k++)
    {
        float z = 1.7 + k * .95;
        float2 q = p * z + float2(k * 7.3 + M.x * .12 * (4 - k), k * 3.17);
        if (k == 3) q.x += T * .16;
        float2 g = floor(q), f = frac(q) - .5, r = h22(g + k * 31);
        float d = length(f - (r - .5) * .42), rad = lerp(.045, .30, b) * (.45 + .75 * r.y), pw = h21(g * 3.1 + k);
        float hh = h21(g + k * 11 + 5);
        float3 col = hh < .3 ? float3(1, .52, .16) : hh < .5 ? float3(1, .16, .22) : hh < .7 ? float3(.16, .75, 1) : hh < .85 ? float3(.95, .25, .85) : float3(1, .86, .62);
        float on = step(.32, h21(g * 1.7 + k * 3)) * ss(.75, .1, abs((g.y + .5 - k * 3.17) / z + .25)) * (.8 + .2 * sin(T * (.4 + r.x) + r.y * TAU));
        float disc = ss(rad, rad * .84, d) * (.62 + .38 * ss(rad * .5, rad, d));
        c += col * on * disc * lerp(1.9, .26 + .95 * pw * pw * pw, b);
    }
    return c;
}

float3 damla(float2 p, float s, float t)
{
    float col = floor(p.x * s);
    float2 q = float2(p.x * s, p.y * s * .25 + t * (.05 + .05 * h11(col + s)) + h11(col * 3.1) * 9);
    float2 id = floor(q), f = frac(q) - .5, r = h22(id + s);
    float tt = t * (.55 + .4 * r.x) + r.y * TAU;
    float y0 = -sin(tt + sin(tt + sin(tt) * .5)) * .40, x0 = (r.x - .5) * .55 + sin(f.y * 9 + r.y * TAU) * .05;
    float on = step(1 - dolu(.58, 1), h21(id + 9.1));
    float dx = f.x - x0, dy = (f.y - y0) * 4, up = f.y - y0;
    float drop = ss(.17, .09, length(float2(dx, dy * (dy > 0 ? .75 : 1))));
    float w = .10 * sqrt(saturate(1 - up / max(.5 - y0, .01)));
    float tr = ss(w, w * .5, abs(dx)) * ss(-.01, .02, up);
    float dy2 = (frac(f.y * 9) - .5) * .45;
    float bead = ss(.075, .03, length(float2(dx, dy2))) * ss(-.01, .04, up) * step(.4, h21(float2(floor(f.y * 9), id.x + id.y * 7))) * saturate(1 - up * 1.6);
    return float3(drop * float2(dx, dy) + bead * float2(dx, dy2), max(drop, max(tr * .75, bead))) * on;
}

float4 cam(float4 sp : SV_Position) : SV_Target
{
    float2 p = uv(sp);
    float3 a = damla(p, 3.4, T), b = damla(p + 3.7, 6.2, T * 1.15);
    float2 q = p * 17, g = floor(q), f = frac(q) - .5, r = h22(g);
    float life = frac(T * .045 + r.x), rad = .22 * r.y * ss(0, .06, life) * ss(1, .4, life);
    float2 o = f - (r - .5) * .5;
    float s = ss(rad, rad * .45, length(o)) * step(1 - dolu(.65, 1), h21(g + 4.4));
    float clear = saturate(max(a.z, b.z) + s);
    float2 off = a.xy * 1.5 + b.xy * 1.1 + o * s * .9;
    float dr = step(.0004, dot(off, off));
    float3 c = sehirIsik(p - off * 4.6 * float2(1, 1.3) + float2(0, -.12 * dr), lerp(.95, lerp(.30, .55, dr), clear));
    float mist = fbm(p * 1.6 + float2(T * .02, 0), 3);
    c = lerp(c + float3(.045, .05, .07) * (.5 + mist), c * (1.1 + 1.1 * dr) + float3(.05, .05, .07) * dr, clear);
    c += pow(saturate(dot(normalize(float3(off * 6, .5)), normalize(float3(-.4, .7, .55)))), 24) * clear * .35 * step(.002, dot(off, off));
    c += yagmur(p * float2(.7, .8)) * .05;
    return fin(c * 1.15, sp);
}

// ------------------------------------------------------------------ 5. torii

float4 petal(float2 p, float z, float k)
{
    float2 q = p * z + float2(-T * (.16 + .03 * k) + k * 4.7 + M.x * .15 * z * .3, T * (.20 + .035 * k) + k * 2.9);
    float2 g = floor(q), f = frac(q) - .5, r = h22(g + k * 17);
    f -= (r - .5) * .55 + .09 * float2(sin(T * .9 + r.x * TAU), cos(T * .7 + r.y * TAU));
    f = turn(f, T * (r.x - .5) * 1.8 + r.y * TAU);
    f.x /= .35 + .65 * abs(cos(T * (.7 + r.y) + r.x * TAU)); // havada donerken incelir
    float rad = .085 + .04 * r.y, soft = k < .5 ? .055 : .012;
    float d = length(f * float2(1, 1.7)) - rad + .05 * ss(.035, 0, abs(f.y)) * ss(0, rad, f.x);
    float3 col = lerp(float3(1, .55, .68), float3(1, .86, .90), saturate(.5 + f.x * 7));
    return float4(col, ss(soft, -soft, d) * step(.55, h21(g + 6.1)) * (k < .5 ? .6 : 1));
}

float4 torii(float4 sp : SV_Position) : SV_Target
{
    float2 p = uv(sp), q = p;
    float hz = -.34, px = 2 / R.y, dep = max(hz - p.y, 0);
    if (dep > 0)
    {
        q.y = hz + dep * 1.05;
        q.x += (vn(float2(p.x * 7, dep * 58 / (.25 + dep) - T * .9)) - .5) * .11 * (.12 + dep * 1.6);
    }
    float h = q.y - hz;
    float3 c = lerp(float3(1.05, .60, .34), float3(.90, .30, .38), ss(0, .42, h));
    c = lerp(c, float3(.30, .14, .40), ss(.32, .85, h));
    c = lerp(c, float3(.07, .06, .22), ss(.75, 1.4, h));
    c += stars(q * 15, .25) * ss(.75, 1.3, h) * .9;
    float2 sc = float2(M.x * -.015, hz + .46);
    float d = length(q - sc) - .40;
    float3 sun = lerp(float3(1.35, .42, .28), float3(1.5, 1.05, .60), ss(hz + .05, hz + .85, q.y));
    c += float3(1, .42, .22) * .55 * exp(-max(d, 0) * 3.2);
    c = lerp(c, sun, ss(px, -px, d));
    float cl = fbm(float2(q.x * 1.1 + T * .012, h * 6.5 + 3), 5);
    c = lerp(c, lerp(float3(1.1, .48, .40), float3(.42, .16, .38), ss(.1, .8, h)), ss(.50, .74, cl) * ss(.03, .2, h) * .75);

    float fx = abs(q.x + .98 + M.x * -.02);
    float peak = .60 * exp(-fx * 1.75) - .035 * exp(-fx * fx * 240) + .008 * (vn(float2(q.x * 30, 2)) - .5), t = h - peak;
    float snow = ss(.02, -.02, .34 + .07 * (vn(float2(q.x * 22, 5)) + vn(float2(q.x * 55, 8)) * .5) - h);
    c = lerp(c, lerp(lerp(float3(.70, .27, .36), float3(.34, .15, .36), ss(0, .30, h)), float3(1, .70, .66), snow * .85), ss(px, -px, t));
    [unroll] for (int m = 0; m < 2; m++)
    {
        float x = q.x + M.x * -.03 * (m + 1);
        float top = (.17 - .07 * m) * ridge(x * (1.3 + m), 13 + m * 5.) * ss(.15, 1.3 - m * .2, abs(x + .15 * m)) + .012;
        c = lerp(c, m ? float3(.20, .08, .22) : float3(.48, .18, .30), ss(px, -px, h - top));
    }
    if (dep > 0)
    {
        c = lerp(c * float3(.80, .74, .84), float3(.16, .09, .25), saturate(dep * .95));
        float gl = vn(float2(p.x * 16, dep * 130 / (.3 + dep) - T * 1.6));
        c += float3(1.2, .55, .30) * ss(.70, .95, gl) * exp(-abs(p.x - sc.x) * 3.4) * .75;
    }
    float2 b = float2(q.x + M.x * -.045 - .02, h);
    float gate = min(box(float2(abs(b.x) - .315 + b.y * .035, b.y - .30), float2(.026, .34)), box(float2(b.x, b.y - .50), float2(.41, .022)));
    float curve = .665 + .20 * b.x * b.x;
    gate = min(gate, box(float2(b.x, b.y - curve), float2(.53, .026)));
    gate = min(gate, box(float2(b.x, b.y - curve + .05), float2(.47, .016)));
    gate = min(gate, box(float2(b.x, b.y - .585), float2(.030, .08)));
    float lit = ss(.03, 0, abs(gate)) * .35 + .12 * vn(b * float2(40, 6));
    float3 wood = lerp(float3(.13, .022, .05), float3(.62, .10, .09), lit);
    c = lerp(c, dep > 0 ? wood * .8 + float3(.05, .02, .06) : wood, ss(px, -px, gate));
    float4 e = petal(p, 6.5, 3); c = lerp(c, e.rgb * float3(.95, .70, .75), e.a * .8);
    e = petal(p, 4.2, 2); c = lerp(c, e.rgb * float3(1, .82, .86), e.a * .9);
    e = petal(p, 2.8, 1); c = lerp(c, e.rgb, e.a);
    e = petal(p, 1.35, 0); c = lerp(c, e.rgb, e.a * .7);
    return fin(c * .95, sp);
}

// ------------------------------------------------------------------ 6. siber sehir

float4 siber(float4 sp : SV_Position) : SV_Target
{
    float2 p = uv(sp), q = p;
    float hz = -.62, px = 2 / R.y, dep = max(hz - p.y, 0);
    if (dep > 0)
    {
        q.y = hz + dep * 1.6;
        q.x += (vn(float2(p.x * 10, dep * 50 - T * .4)) - .5) * .09 * (.2 + dep * 2.5);
    }
    float h = q.y - hz;
    float3 fog = lerp(float3(.52, .10, .42), float3(.05, .16, .30), ss(0, 1.15, h));
    float3 c = 0;
    float open = 1; // onden arkaya: onunde bina olan hicbir sey hesaplanmaz
    [loop] for (int n = 0; n < 5 && open > 0; n++)
    {
        int k = 4 - n;
        float z = 7.2 - k * 1.25, near = k / 4.;
        float x = q.x * z + k * 13.7 + M.x * -.12 * (k + 1) + T * .012 * (k + 1), id = floor(x), f = frac(x);
        float r = h11(id + k * 57.3), r2 = h11(id * 1.7 + k * 9.1);
        float top = (1.42 - .20 * k) * (.30 + .75 * r * r) * (k == 4 ? ss(.35, 1.4, abs(q.x + (.5 - f) / z)) * .95 + .16 : 1);
        float gap = .05 + .16 * r2, step2 = top * (.80 + .15 * r2), wide = f > gap && f < 1 - gap, slim = f > gap + .16 && f < .84 - gap;
        float in1 = (wide && h < step2) || (slim && h < top) ? 1 : 0;
        float ant = step(abs(f - .5), .012 * z * .35) * step(h, top + .10 * r2 + .04) * step(.5, r2);
        float haze = (.30 - .045 * k) * exp(-h * (1.5 + k * .4));
        c += open * haze * fog * 1.05;
        open *= 1 - haze;
        c += open * float3(1, .1, .1) * exp(-length(float2((f - .5) / z * 1.0, h - top - .10 * r2 - .04)) * 90) * step(.5, r2) * (.5 + .5 * sin(T * 1.6 + r * 9)) * 1.4;
        [branch] if (in1 + ant <= 0) continue;
        float3 body = lerp(fog * .75, float3(.012, .014, .045), .35 + .65 * near) * (.75 + .5 * ss(top, 0, h));
        float wd = 1 + .9 * near;
        float2 wv = float2((f - gap) * floor((6 + r * 5) * wd), h * z * 5.2 * wd), wi = floor(wv), wf = frac(wv);
        float rnd = h21(wi + id * 7.7 + k * 3), on = step(.60 - .12 * r2, rnd) * (.7 + .3 * sin(T * .4 * rnd + rnd * 90));
        float win = ss(.10, .22, wf.x) * ss(.92, .80, wf.x) * ss(.20, .32, wf.y) * ss(.86, .74, wf.y);
        float hue = h11(id * 3.3 + k);
        float3 wc = hue < .4 ? float3(.25, .85, 1) : hue < .65 ? float3(1, .35, .80) : float3(1, .72, .35);
        body += wc * win * on * (.35 + .75 * near);
        float sg = step(.66, h11(id + 31.7 + k)); // dikey neon tabela
        float2 sb = float2(f - (gap + .11), h - top * .52);
        float sd = box(sb, float2(.035, top * .20));
        float3 sc = h11(id + 5.5) < .5 ? float3(1, .12, .62) : float3(.10, 1, .92);
        float fl = .85 + .15 * step(.08, frac(T * .7 + r * 9)) ;
        body += sc * sg * fl * (ss(.012, -.004, abs(sd)) * 1.5 + .28 * exp(-max(sd, 0) * 16) + ss(.0, -.01, sd) * step(.45, h21(floor(sb * float2(60, 26)) + id)) * .8);
        c += open * body;
        open = 0;
    }
    [branch] if (open > 0)
    {
        float cl = fbm(q * float2(1.1, 2.2) + float2(T * .02, 4), 4);
        c += open * (lerp(fog, float3(.012, .02, .07), ss(.45, 1.7, h)) + float3(.36, .07, .32) * ss(.45, .85, cl) * ss(1.7, .5, h) * .5);
    }
    [unroll] for (int m = 0; m < 5; m++) // ucan araclar
    {
        float dir = m % 2 ? 1 : -1, y = .48 + m * .14, sz = .010 - m * .0012;
        [branch] if (abs(h - y) > .115) continue;
        float cx = frac(q.x * .28 * (1 + m * .2) * dir - T * (.035 + .008 * m) + m * .37) - .5;
        float2 e = float2(cx / (.28 * (1 + m * .2)), h - y - .015 * sin(T * .4 + m * 2));
        float3 lc = dir > 0 ? float3(1, .32, .25) : float3(.65, .9, 1);
        c += lc * (exp(-length(e * float2(1, 1.4)) / sz) * 1.6 + .22 * exp(-abs(e.y) / (sz * .5)) * ss(.24, 0, e.x) * ss(-.004, .01, e.x));
    }
    if (dep > 0) c = c * lerp(.72, .30, saturate(dep * 2.4)) + float3(.02, .01, .035);
    c += float3(.8, .22, .6) * exp(-abs(p.y - hz) * 34) * .28;
    c += yagmur(p) * float3(.55, .65, .85) * .55;
    return fin(c * 1.15, sp);
}

// ------------------------------------------------------------------ 7. atesbocekleri

float4 orman(float4 sp : SV_Position) : SV_Target
{
    float2 p = uv(sp), mo = float2(.55 + M.x * -.01, .27);
    float px = 2 / R.y, d = length(p - mo);
    float3 c = lerp(float3(.05, .17, .17), float3(.015, .05, .085), ss(-.6, 1, p.y));
    c += float3(.36, .62, .55) * .40 * exp(-d * 1.55);
    c += float3(.95, 1, .90) * (.42 * ss(.20, .0, d) + .26 * exp(-d * 7));
    c += stars(p * 13, .2) * ss(.3, .9, p.y) * .35;
    float ang = atan2(p.y - mo.y, p.x - mo.x);
    float ray = vn(float2(ang * 7 + T * .03, 1)) * .6 + vn(float2(ang * 17 - T * .045, 7)) * .4;

    [unroll] for (int k = 0; k < 6; k++)
    {
        float near = k / 5., z = 5.4 - k * .78, x = p.x * z + k * 7.9 + M.x * -.09 * (k + 1), id = floor(x), f = frac(x) - .5;
        float r = h11(id + k * 41), r2 = h11(id * 2.3 + k);
        float lean = (vn(float2(p.y * 1.3 + r * 40, k)) - .5) * .20 + (r2 - .5) * .12 * p.y;
        float w = (.050 + .055 * r) * (1 + .35 * near) * (1 + .5 * exp(-(p.y + .9) * 3.2)) + .008 * vn(float2(p.y * 22, id));
        float tr = ss(px * z, -px * z, abs(f - (r - .5) * .38 - lean) - w) * step(.16, r2);
        float up = p.y - (.94 - .12 * near), can = 0, ground = 0;
        [branch] if (up > -.68) // yaprak yalnizca ustte, ot yalnizca altta hesaplanir
        {
            float leaf = fbm(float2(p.x * (2.4 + k * .5) + k * 5.3 + M.x * -.03 * (k + 1), p.y * 3 + k * 3 + sin(T * .3 + k) * .015), 4);
            can = ss(-.02, .03, leaf - .62 + (up + .28) * .95);
        }
        [branch] if (p.y < -.45)
        {
            float gr = p.y + .68 + .24 * near - .10 * vn(float2(p.x * 2.2 + k * 9, k));
            float blade = .055 * near * vn(float2(p.x * 60 + sin(T * .6 + p.x * 3) * .4, k)) + .035 * vn(float2(p.x * 24, k + 5));
            ground = ss(px, -px, gr - blade);
        }
        float3 col = lerp(float3(.085, .22, .21), float3(.004, .014, .018), pow(near, .7));
        c = lerp(c, col * (1 + .35 * exp(-d * 2)), saturate(max(tr, max(can, ground))));
        if (k < 5) c += float3(.16, .33, .29) * (1 - near) * .40 * ss(.32, .75, fbm(float2(p.x * 1.2 + T * .025 * (1 + near) + k * 4, p.y * 2.6 + k), 2)) * exp(-abs(p.y + .38) * 1.9);
        if (k < 4) c += float3(.45, .72, .58) * .060 * ss(.45, .85, ray) * exp(-d * 1.1);
    }
    [unroll] for (int m = 0; m < 4; m++)
    {
        float z = 1.7 + m * 1.05;
        float2 q = p * z + float2(m * 6.1 + M.x * -.25 / (m + 1), m * 3.7 + T * .02), g = floor(q), f = frac(q) - .5, r = h22(g + m * 29);
        float t = T * (.28 + .2 * r.x) + r.y * TAU;
        f -= (r - .5) * .34 + .10 * float2(sin(t) + .4 * sin(t * 2.3), cos(t * .8));
        float dc = length(f), e = dc / z * 2.2, pulse = pow(.5 + .5 * sin(T * (.7 + r.y) + r.x * TAU), 3);
        c += float3(.85, 1, .30) * step(.30, h21(g + 8.8)) * ss(.60, -.30, p.y) * pulse * (ss(.016, .003, e) * 1.6 + .0013 / (e * e + .0018) * ss(.19, .02, dc));
    }
    return fin(c * 1.25, sp);
}

// ------------------------------------------------------------------ 8. derin uzay

float4 uzay(float4 sp : SV_Position) : SV_Target
{
    float2 p = uv(sp), q = p * .9 + M * .03 + float2(T * .006, 0);
    float2 w = float2(fbm(q * 1.1 + 2, 4), fbm(q * 1.1 + float2(7.3, 1.9) + T * .008, 4));
    float n = fbm(q * 1.2 + w * 1.6, 5), n2 = fbm(q * 1.6 - w * 1.4 + 9, 5);
    float dust = fbm(q * 3.4 + w * 2.4 + 21, 4);
    float3 c = float3(.010, .012, .035);
    c += float3(.14, .24, .80) * pow(ss(.28, .90, n), 1.5) * .95;
    c += float3(.72, .18, .62) * pow(ss(.34, .92, n2), 1.9) * .95;
    c += float3(1, .55, .34) * pow(ss(.52, .92, n * .55 + n2 * .55), 2) * 1.5;
    c *= 1 - .66 * ss(.36, .80, dust);
    c += stars(p * 9 + M * .10, .30) * float3(1, .95, .9) * 1.25 + stars(p * 19 + M * .06 + 5, .30) * float3(.8, .9, 1.1) * .8 + stars(p * 38 + M * .03, .25) * .45;
    [unroll] for (int k = 0; k < 6; k++)
    {
        float2 s = float2(h11(k * 3.1 + 1) * 3.4 - 1.7, h11(k * 7.7 + 2) * 1.9 - .95) + M * .05, d = p - s;
        float b = .5 + .5 * sin(T * (.5 + h11(k)) + k * 2.);
        float3 col = k % 2 ? float3(.7, .85, 1) : float3(1, .82, .62);
        c += col * (.0011 / (dot(d, d) + .0004) * .30 + exp(-abs(d.x) * 160) * exp(-abs(d.y) * 15) * .7 + exp(-abs(d.y) * 160) * exp(-abs(d.x) * 15) * .7) * (.35 + .35 * b);
    }
    float2 o = p - float2(.88, -.36) + M * -.04; // halkali gezegen
    float rad = .40, r = length(o), px = 2 / R.y;
    float2 e = turn(o, .38);
    float ring = length(e * float2(1, 4.6)), rg = ss(.55, .57, ring) * ss(.86, .84, ring) * (.40 + .60 * vn(float2(ring * 46, 3))) * (1 - .9 * ss(.012, 0, abs(ring - .72) - .006));
    float3 li = normalize(float3(-.75, .55, .30));
    float3 rc = float3(.95, .78, .62)  * .85;
    float2 ld = normalize(li.xy); // gezegenin halkaya dusen golgesi
    float3 rb = rc * (1 - .88 * ss(rad * 1.02, rad * .92, abs(dot(o, float2(-ld.y, ld.x)))) * ss(0, .06, dot(o, -ld)));
    float back = step(0, e.y);
    c = lerp(c, rb, rg * back * .85);
    if (r < rad + px)
    {
        float3 nn = float3(o, sqrt(max(rad * rad - r * r, 0))) / rad;
        float2 b = turn(nn.xy, .38);
        float bands = fbm(float2(b.y * 7 + .35 * fbm(float2(b.x * 3 + T * .02, b.y * 9), 3), 2), 4);
        float3 sf = lerp(float3(.72, .36, .24), float3(1, .82, .60), ss(.25, .75, bands));
        float df = saturate(dot(nn, li) * 1.15 + .06);
        float3 pl = sf * df * 1.25 + float3(.35, .55, 1) * pow(1 - nn.z, 3) * (.08 + df) * .9;
        c = lerp(c, pl, ss(px, -px, r - rad));
    }
    c += float3(.35, .50, 1) * .20 * exp(-max(r - rad, 0) * 20) * saturate(dot(normalize(o + 1e-4), li.xy) + .25) * step(rad, r);
    c = lerp(c, rb, rg * (1 - back) * .88);
    return fin(c * 1.15, sp);
}

// ------------------------------------------------------------------ 9. akiskan renkler

float4 ipek(float4 sp : SV_Position) : SV_Target
{
    float2 p = uv(sp) * .62 + M * .05;
    float t = T * .045;
    float2 a = float2(fbm(p * 1.1 + t, 3), fbm(p * 1.1 + float2(5.2, 1.3) - t * .8, 3));
    float2 b = float2(fbm(p * 1.2 + a * 2.6 + float2(1.7, 9.2) + t * .7, 3), fbm(p * 1.2 + a * 2.6 + float2(8.3, 2.8) - t * .6, 3));
    float f = fbm(p * 1.3 + b * 2.9, 4);
    float s = sin((f * 2.1 + a.x * 1.2 + b.y * .8) * 9 + t * 4);
    float2 g = float2(ddx_fine(s), ddy_fine(s)) * R.y * .055;
    float3 n = normalize(float3(-g.x, g.y, 1));
    float3 c = lerp(float3(.07, .03, .30), float3(.95, .16, .46), ss(.28, .70, b.x + .10 * s));
    c = lerp(c, float3(.05, .62, .92), ss(.42, .78, a.y + .08 * s) * .85);
    c = lerp(c, float3(1, .66, .26), ss(.50, .74, f) * .80);
    float df = .40 + .75 * saturate(dot(n, normalize(float3(-.5, .65, .75))));
    float spc = pow(saturate(dot(n, normalize(float3(-.35, .5, 1)))), 26);
    c = c * df + spc * .30 * float3(1, .92, .95) + c * .22 * ss(.2, 1, s);
    return fin(c * 1.12, sp);
}
