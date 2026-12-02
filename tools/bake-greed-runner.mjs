import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

// Input data is the CC0 MakeHuman base.obj, default.mhskel and default_weights.mhw.
// Bake only the visible game geometry, the bind joints and four skin weights per vertex.
const [source, destination] = process.argv.slice(2);
if (!source || !destination) throw new Error('Provide the source data directory and output asset path.');
const rig = JSON.parse(readFileSync(join(source, 'default.mhskel'), 'utf8'));
const weights = JSON.parse(readFileSync(join(source, 'default_weights.mhw'), 'utf8')).weights;
const vertices = [];
const faces = [];
const fittedClothing = [];
let group = '';
for (const line of readFileSync(join(source, 'base.obj'), 'utf8').split(/\r?\n/)) {
    const [token, ...fields] = line.trim().split(/\s+/);
    if (token === 'v') vertices.push(fields.map(Number));
    if (token === 'g') group = fields[0];
    if (token !== 'f') continue;
    const face = fields.map(field => Number(field.split('/')[0]) - 1);
    if (group === 'body') faces.push(face);
    if (group === 'helper-tights') fittedClothing.push(face);
}

const footHeight = Math.min(...faces.flatMap(face => face.map(index => vertices[index][1])));
const rounded = value => Math.round(value * 100000) / 100000;
const meter = ([x, y, z]) => [rounded(x / 10), rounded((y - footHeight) / 10), rounded(z / 10)];
const joints = [];
const jointsByName = new Map();
function addJoint(name) {
    if (jointsByName.has(name)) return jointsByName.get(name);
    const bone = rig.bones[name];
    const parent = bone.parent ? addJoint(bone.parent) : -1;
    const points = rig.joints[bone.head];
    const sum = points.reduce((total, point) => total.map((value, axis) => value + vertices[point][axis]), [0, 0, 0]);
    const [x, y, z] = meter(sum.map(value => value / points.length));
    const index = joints.length;
    jointsByName.set(name, index);
    joints.push({ name, parent, x, y, z });
    return index;
}
for (const name of Object.keys(rig.bones)) addJoint(name);

const weightsByVertex = Array.from({ length: vertices.length }, () => []);
for (const [joint, entries] of Object.entries(weights)) {
    for (const [vertex, weight] of entries) weightsByVertex[vertex].push([jointsByName.get(joint), weight]);
}
const positions = [];
const colors = [];
const textiles = [];
const triangles = [];
const influences = [];
const strengths = [];
const bodyIndices = new Map();
const clothIndices = new Map();
const skin = 0;
const leather = 40;
const hair = 88;
const bronze = 156;
const cloth = 255;

function writeVertex(sourceIndex, clothing) {
    const ids = clothing ? clothIndices : bodyIndices;
    if (ids.has(sourceIndex)) return ids.get(sourceIndex);
    const [x, y, z] = meter(vertices[sourceIndex]);
    const index = positions.length / 3;
    ids.set(sourceIndex, index);
    const around = Math.atan2(x, z - 0.035);
    let material = skin;
    if (clothing) {
        positions.push(x, y, z);
        const color = y < 0.95 ? [147, 120, 92] : [197, 169, 138];
        colors.push(...shade(color, 0.95 + 0.05 * Math.cos(around * 7 + y * 6)));
        material = cloth;
    } else {
        positions.push(x, y, z);
        const scalp = y > 1.51 && (y > 1.60 || z < 0.01);
        const sandals = y < 0.018 || (y < 0.085 && z > 0.074 && z < 0.110);
        const tone = [159, 106, 73];
        colors.push(...(scalp ? [31, 24, 21] : sandals ? [62, 40, 27] : tone));
        material = scalp ? hair : sandals ? leather : skin;
    }
    textiles.push(material);

    const best = weightsByVertex[sourceIndex].sort((a, b) => b[1] - a[1]).slice(0, 4);
    if (best.length === 0) throw new Error(`Missing skin weights at source vertex ${sourceIndex}.`);
    const sum = best.reduce((total, entry) => total + entry[1], 0);
    for (let i = 0; i < 4; i++) {
        influences.push(best[i]?.[0] ?? 0);
        strengths.push(best[i] ? rounded(best[i][1] / sum) : 0);
    }
    return index;
}

function triangulate(face, clothing) {
    const ids = face.map(index => writeVertex(index, clothing));
    for (let i = 1; i + 1 < ids.length; i++) triangles.push(ids[0], ids[i], ids[i + 1]);
}

function isUnderTunica([x, y]) {
    return y > -2 && y < 5.65 && Math.abs(x) < 1.98;
}
for (const face of faces) {
    // Omit the concealed body surface and any internal geometry around the hips.
    if (!face.every(index => isUnderTunica(vertices[index]))) triangulate(face, false);
}
for (const face of fittedClothing) {
    if (face.some(index => isUnderTunica(vertices[index]))) triangulate(face, true);
}

function shade(color, amount) {
    return color.map(channel => Math.max(0, Math.min(255, Math.round(channel * amount))));
}

function vertex(point, color, material, weights) {
    positions.push(...point.map(rounded));
    colors.push(...color);
    textiles.push(material);
    weights.sort((a, b) => b[1] - a[1]);
    for (let i = 0; i < 4; i++) {
        influences.push(weights[i]?.[0] ?? 0);
        strengths.push(rounded(weights[i]?.[1] ?? 0));
    }
}

function addSheet(rows, columns, sample, { closed = false, reverse = false } = {}) {
    const first = positions.length / 3;
    const stride = closed ? columns : columns + 1;
    for (let row = 0; row <= rows; row++) {
        for (let column = 0; column < stride; column++) {
            vertex(...sample(row / rows, column / columns));
            if (row === rows || column === columns) continue;
            const a = first + row * stride + column;
            const b = first + row * stride + (column + 1) % stride;
            const c = a + stride, d = b + stride;
            if (reverse) triangles.push(a, b, c, b, d, c);
            else triangles.push(a, c, b, b, c, d);
        }
    }
}

const pelvis = jointsByName.get('root');
const leftThigh = jointsByName.get('upperleg01.L');
const rightThigh = jointsByName.get('upperleg01.R');
const torso = jointsByName.get('spine01');
const head = jointsByName.get('head');
const tau = Math.PI * 2;
const lerp = (a, b, t) => a + (b - a) * t;

// The outer linen wraps open above the knee. The side folds follow their own thigh,
// while the overlap over the center stays with the pelvis.
function addWrap({ upper, length, start, sweep, layer, linen }) {
    addSheet(21, 66, (t, u) => {
        const angle = start + u * sweep;
        const side = Math.sin(angle), forward = Math.cos(angle);
        const fold = Math.cos(angle * 9 + t * 3.9 + Math.sin(angle * 4));
        const ripple = Math.cos(angle * 19 - t * 4.3) * 0.003 * t;
        const drape = Math.sin(t * Math.PI * 0.84);
        const drop = length * (0.92 - forward * 0.15 + side * (layer > 0 ? 0.12 : 0.055));
        const edge = Math.pow(Math.sin(u * Math.PI), 0.45);
        const volume = (0.007 + 0.012 * drape) * fold + ripple;
        const x = side * (0.204 + 0.084 * t + volume + layer);
        const y = upper - t * drop + t * t * (0.014 * fold + 0.037 * (1 - edge));
        const z = 0.019 + forward * (0.152 + 0.081 * t + volume + layer);
        const swing = t * (0.39 + 0.42 * Math.abs(side));
        const left = swing * (side * 0.5 + 0.5);
        const right = swing - left;
        const hem = t > 0.94 ? 0.84 + (1 - t) * 2.2 : 1;
        return [[x, y, z], shade(linen, hem * (0.91 + fold * 0.09)), cloth,
            [[pelvis, 1 - swing], [leftThigh, left], [rightThigh, right]]];
    });
}

addWrap({ upper: 0.951, length: 0.420, start: -1.10, sweep: 6.12, layer: 0,
    linen: [180, 151, 122] });
addWrap({ upper: 0.948, length: 0.276, start: 1.06, sweep: 4.83, layer: 0.017,
    linen: [224, 200, 163] });

// Wrapped waist band with two narrow woven edges.
addSheet(9, 48, (t, u) => {
    const angle = u * tau;
    const fold = Math.cos(t * 16 + angle * 3);
    const radius = 0.003 * fold;
    const color = t < 0.10 || t > 0.90 ? [118, 86, 53] : [30, 79, 79];
    return [[Math.sin(angle) * (0.219 + 0.022 * t + radius),
        1.014 - 0.081 * t, 0.020 + Math.cos(angle) * (0.171 + 0.022 * t + radius)],
        shade(color, 0.92 + fold * 0.08), cloth, [[pelvis, 1]]];
}, { closed: true });

function sashCenter(t) {
    const curve = Math.sin(t * 2.28);
    return [0.153 + 0.148 * curve, 0.987 - 0.423 * t, -0.133 - t * 0.151 - curve * 0.035];
}

const sashJoints = [];
for (const [name, at] of [['greed_sash_top', 0.16], ['greed_sash_end', 0.61]]) {
    const [x, y, z] = sashCenter(at).map(rounded);
    const parent = sashJoints.at(-1) ?? pelvis;
    sashJoints.push(joints.length);
    joints.push({ name, parent, x, y, z });
}

// Use two joints to let the tip lag behind the hip without dragging the belt.
addSheet(24, 25, (t, u) => {
    const fold = Math.sin(u * 17 - t * 3.0);
    const [cx, cy, cz] = sashCenter(t);
    const x = cx + (u - 0.5) * (0.128 + 0.066 * t);
    const y = cy + (u - 0.5) * (0.024 + 0.108 * t * t);
    const z = cz + fold * 0.016;
    const border = u < 0.081 || u > 0.919 || t > 0.95;
    const stitch = (u < 0.16 || u > 0.84) && Math.abs(Math.sin(t * 45 + u * 13)) > 0.77;
    const color = border ? [159, 119, 68] : stitch ? [94, 97, 64] : [27, 78, 75];
    const free = Math.sin(t * Math.PI * 0.5) * 0.80;
    const tip = Math.max(0, (t - 0.40) / 0.60) * free * 0.87;
    const leg = t * 0.12;
    return [[x, y, z], shade(color, 0.92 + fold * 0.08), cloth,
        [[pelvis, 1 - free - leg], [leftThigh, leg], [sashJoints[0], free - tip], [sashJoints[1], tip]]];
}, { reverse: true });

// A broad folded shoulder wrap hangs in front of the braid at the base of the neck.
addSheet(21, 32, (t, u) => {
    const arc = Math.sin(u * Math.PI);
    const fold = Math.cos(t * 23 - arc * 3.5 + u * 2.2) + 0.24 * Math.sin(t * 48 + u * 6);
    const x = (u - 0.5) * (0.403 - t * 0.172) - 0.046 * t;
    const y = 1.402 - 0.052 * arc - 0.027 * u - t * (0.100 + arc * 0.074);
    const z = -0.042 - arc * (0.032 + Math.sin(t * Math.PI) * 0.025) - 0.034 * t - fold * 0.010;
    const seam = t > 0.92 || u < 0.046 || u > 0.96;
    return [[x, y, z], shade(seam ? [187, 157, 121] : [226, 203, 172], 0.91 + 0.073 * fold), cloth, [[torso, 1]]];
}, { reverse: true });

// Scalp strands sweep to the nape. The front stops above the face and ears.
addSheet(19, 48, (t, u) => {
    const angle = u * tau;
    const facing = Math.cos(angle);
    const latitude = lerp(0.006, 1.53 - 0.70 * facing, t);
    const along = angle + 0.15 * Math.sin(latitude);
    const grooves = Math.cos(along * 22 + Math.sin(latitude * 2.2) * 2.3);
    const radius = Math.sin(latitude) * (1.0 + (0.019 * grooves + 0.009 * Math.sin(along * 9)) * t);
    return [[Math.sin(angle) * 0.094 * radius, 1.556 + Math.cos(latitude) * 0.121,
        0.065 + Math.cos(angle) * 0.128 * radius],
        shade([26, 23, 21], 1.0 + 0.21 * grooves), hair, [[head, 1]]];
}, { closed: true });

const braidCenter = t => [0.006 + 0.039 * t * t, 1.511 - 0.327 * t, -0.056 - 0.142 * t + 0.030 * t * t];
const braidJoints = [];
let parent = head;
for (const [index, name] of ['greed_braid_top', 'greed_braid_middle', 'greed_braid_end'].entries()) {
    const [x, y, z] = braidCenter(index / 3).map(rounded);
    braidJoints.push(joints.length);
    joints.push({ name, parent, x, y, z });
    parent = braidJoints[index];
}

function braidWeights(t) {
    const step = t * braidJoints.length;
    const upper = Math.min(Math.floor(step), braidJoints.length - 1);
    const lower = Math.min(upper + 1, braidJoints.length - 1);
    const blend = lower === upper ? 0 : step - upper;
    return [[braidJoints[upper], 1 - blend], [braidJoints[lower], blend]];
}

// Large interlaced locks form three rounded strands rather than a single shaded cylinder.
for (let lock = 0; lock < 3; lock++) {
    addSheet(56, 12, (t, u) => {
        const [x, y, z] = braidCenter(t);
        const strand = t * tau * 2.42 + lock * tau / 3;
        const angle = u * tau;
        const outer = lerp(0.016, 0.008, t);
        const closing = 1 - 0.66 * Math.pow(t, 10);
        const radius = lerp(0.019, 0.013, t) * closing;
        const gloss = 0.85 + 0.18 * Math.cos(angle - strand) + 0.10 * Math.cos(u * tau * 4);
        return [[x + Math.sin(strand) * outer * closing + Math.sin(angle) * radius,
            y, z + Math.cos(strand) * outer * closing + Math.cos(angle) * radius],
            shade([31, 26, 23], gloss), hair, braidWeights(t)];
    }, { closed: true });
}

for (const knot of [0.055, 0.91]) {
    addSheet(4, 24, (t, u) => {
        const at = knot + (t - 0.5) * 0.047;
        const [x, y, z] = braidCenter(at);
        const angle = u * tau;
        const radius = lerp(0.038, 0.020, at) + Math.sin(t * Math.PI) * 0.002;
        return [[x + Math.sin(angle) * radius, y, z + Math.cos(angle) * radius],
            shade([164, 116, 67], 0.78 + 0.22 * Math.sin(t * Math.PI)), bronze, braidWeights(at)];
    }, { closed: true });
}

for (const suffix of ['.L', '.R']) {
    const forearm = jointsByName.get('lowerarm01' + suffix);
    const wrist = joints[jointsByName.get('wrist' + suffix)];
    const elbow = joints[forearm];
    const dx = wrist.x - elbow.x, dz = wrist.z - elbow.z;
    const horizontal = Math.hypot(dx, dz);
    addSheet(12, 24, (t, u) => {
        const along = lerp(0.48, 0.94, t);
        const angle = u * tau;
        const bevel = 0.004 * Math.sin(t * Math.PI);
        const radius = lerp(0.053, 0.037, t) + bevel;
        const inner = (t > 0.14 && t < 0.25) || (t > 0.75 && t < 0.86);
        const material = inner ? leather : bronze;
        return [[lerp(elbow.x, wrist.x, along) + Math.cos(angle) * dz / horizontal * radius,
            lerp(elbow.y, wrist.y, along) + Math.sin(angle) * radius,
            lerp(elbow.z, wrist.z, along) - Math.cos(angle) * dx / horizontal * radius],
            shade(inner ? [67, 42, 29] : [142, 99, 55], 0.85 + 0.15 * Math.sin(t * Math.PI)),
            material, [[forearm, 1]]];
    }, { closed: true, reverse: true });

    const foot = jointsByName.get('foot' + suffix);
    const x = joints[foot].x;
    for (const slope of [-1, 1]) {
        addSheet(4, 28, (t, u) => {
            const angle = u * tau;
            const front = Math.cos(angle);
            return [[x + Math.sin(angle) * 0.046, 0.104 + slope * front * 0.017 - t * 0.015, 0.003 + front * 0.052],
                shade([78, 50, 31], 0.79 + 0.21 * Math.sin(t * Math.PI)), leather, [[foot, 1]]];
        }, { closed: true });
    }
}
writeFileSync(destination, JSON.stringify({ joints, positions, colors, textiles, triangles, influences, strengths }));
console.log(`${positions.length / 3} vertices, ${triangles.length / 3} triangles, ${joints.length} joints`);
