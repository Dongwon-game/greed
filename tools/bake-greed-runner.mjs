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

function writeVertex(sourceIndex, clothing) {
    const ids = clothing ? clothIndices : bodyIndices;
    if (ids.has(sourceIndex)) return ids.get(sourceIndex);
    const [x, y, z] = meter(vertices[sourceIndex]);
    const index = positions.length / 3;
    ids.set(sourceIndex, index);
    const around = Math.atan2(x, z - 0.035);
    if (clothing) {
        const belt = y > 0.91 && y < 1.01;
        const shoulder = y > 1.30 && Math.abs(x + 0.27 * (y - 1.30)) < 0.18;
        const panel = y < 0.93;
        const looseness = panel ? 0.015 * Math.sin(Math.PI * Math.min(1, (0.93 - y) / 0.28)) : 0;
        positions.push(rounded(x + Math.sin(around) * looseness), y, rounded(z + Math.cos(around) * looseness));
        const color = belt ? [35, 86, 93] : shoulder ? [186, 161, 126]
            : panel ? [185, 153, 116] : [219, 194, 151];
        const pleat = 0.93 + 0.07 * Math.cos(around * 13 + y * 7);
        colors.push(...color.map(value => Math.round(value * pleat)));
    } else {
        positions.push(x, y, z);
        const hair = y > 1.49 && z < 0.16 && (y > 1.56 || z < 0.015);
        const sandals = y < 0.027 || (y < 0.095 && z > 0.074 && z < 0.110)
            || (y < 0.174 && y > 0.108 && Math.abs(Math.sin((y + z * 0.30) * 76)) > 0.76);
        const cuff = Math.abs(x) > 0.37 && y > 1.045 && y < 1.084;
        colors.push(...(hair ? [42, 29, 24] : sandals ? [93, 59, 37] : cuff ? [187, 129, 60] : [173, 115, 81]));
    }
    textiles.push(clothing ? 255 : 0);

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

// Two separate layers on the rear hip leave the runner's knees free during the slide.
function addDrape({ side, front, length, width, tone, trim, swing }) {
    const rootJoint = jointsByName.get('root');
    const thighJoint = jointsByName.get(side > 0 ? 'upperleg01.L' : 'upperleg01.R');
    const rows = 12;
    const columns = 6;
    const base = positions.length / 3;
    for (let row = 0; row <= rows; row++) {
        const t = row / rows;
        const thighWeight = 0.08 + t * 0.54;
        for (let column = 0; column <= columns; column++) {
            const u = column / columns;
            const flare = Math.sin(t * Math.PI * 0.82);
            const fold = Math.cos(u * Math.PI * 3 + t * 2);
            const x = side * (0.092 + swing * t * t) + (u - 0.5) * width * (0.74 + 0.26 * flare);
            const y = 1.002 - length * t + 0.072 * (u - 0.5) * t;
            const z = (front ? 0.123 : -0.136) + (front ? 1 : -1) * (0.052 * flare + fold * 0.013);
            positions.push(rounded(x), rounded(y), rounded(z));
            const color = trim && (column === 0 || column === columns) ? trim : tone;
            colors.push(...color.map(value => Math.round(value * (0.93 + 0.07 * fold))));
            textiles.push(255);
            influences.push(rootJoint, thighJoint, 0, 0);
            strengths.push(rounded(1 - thighWeight), rounded(thighWeight), 0, 0);
            if (row === rows || column === columns) continue;
            const a = base + row * (columns + 1) + column;
            const b = a + 1;
            const c = a + columns + 1;
            if (front) triangles.push(a, c, b, b, c, c + 1);
            else triangles.push(a, b, c, b, c + 1, c);
        }
    }
}
addDrape({ side: -1, front: false, length: 0.34, width: 0.32, tone: [226, 201, 167], swing: 0.053 });
addDrape({ side: 1, front: true, length: 0.26, width: 0.29, tone: [216, 191, 154], swing: 0.035 });
addDrape({ side: 1, front: false, length: 0.41, width: 0.16, tone: [39, 112, 118], trim: [163, 124, 72], swing: 0.151 });

// Lay a folded shoulder cloth over the fitted linen at the back.
const collarStart = positions.length / 3;
const collarRows = 12;
const collarColumns = 16;
const upperSpine = jointsByName.get('spine01');
for (let row = 0; row <= collarRows; row++) {
    const t = row / collarRows;
    for (let column = 0; column <= collarColumns; column++) {
        const u = column / collarColumns;
        const arc = Math.sin(u * Math.PI);
        const fold = Math.cos(t * 28 - arc * 2.8);
        const x = (u - 0.5) * (0.297 - t * 0.085) - 0.023 * t;
        const y = 1.384 - arc * 0.062 - t * (0.068 + arc * 0.069) - u * 0.025;
        const z = -0.060 - arc * (0.034 + Math.sin(t * Math.PI) * 0.012) - fold * 0.004;
        positions.push(rounded(x), rounded(y), rounded(z));
        const color = row === collarRows ? [171, 144, 109] : [224, 200, 165];
        colors.push(...color.map(value => Math.round(value * (0.92 + fold * 0.08))));
        textiles.push(255);
        influences.push(upperSpine, 0, 0, 0);
        strengths.push(1, 0, 0, 0);
        if (row === collarRows || column === collarColumns) continue;
        const a = collarStart + row * (collarColumns + 1) + column;
        const b = a + collarColumns + 1;
        triangles.push(a, a + 1, b, a + 1, b + 1, b);
    }
}

// Blend consecutive braid joints so the tail can move independently of the head.
const braidJointNames = ['greed_braid_top', 'greed_braid_middle', 'greed_braid_end'];
const braidCenter = t => [0.035 + 0.067 * t * t, 1.587 - 0.291 * t, -0.086 - 0.101 * t];
const braidJoints = [];
let parent = jointsByName.get('head');
for (const [index, name] of braidJointNames.entries()) {
    const [x, y, z] = braidCenter(index / braidJointNames.length).map(rounded);
    const joint = joints.length;
    joints.push({ name, parent, x, y, z });
    braidJoints.push(joint);
    parent = joint;
}
const braidStart = positions.length / 3;
const braidSegments = 24;
const braidSides = 10;
for (let ring = 0; ring <= braidSegments; ring++) {
    const t = ring / braidSegments;
    const band = ring === 2 || ring === 19;
    const [x, y, z] = braidCenter(t);
    const blend = t * braidJoints.length;
    const upper = Math.min(Math.floor(blend), braidJoints.length - 1);
    const lower = Math.min(upper + 1, braidJoints.length - 1);
    const lowerWeight = lower === upper ? 0 : blend - upper;
    for (let side = 0; side < braidSides; side++) {
        const angle = side / braidSides * 2 * Math.PI;
        const strand = Math.cos(angle * 3 + t * 53);
        const radius = (0.032 - 0.021 * t) * (1 + 0.22 * strand + (band ? 0.09 : 0));
        positions.push(rounded(x + radius * Math.cos(angle)), rounded(y), rounded(z + radius * Math.sin(angle)));
        const glint = Math.max(0, strand) * 12;
        colors.push(...(band ? [172, 122, 63]
            : [Math.round(32 + glint), Math.round(23 + glint * 0.68), Math.round(19 + glint * 0.45)]));
        textiles.push(0);
        influences.push(braidJoints[upper], braidJoints[lower], 0, 0);
        strengths.push(rounded(1 - lowerWeight), rounded(lowerWeight), 0, 0);
        if (ring === braidSegments) continue;
        const a = braidStart + ring * braidSides + side;
        const b = braidStart + ring * braidSides + (side + 1) % braidSides;
        triangles.push(a, b, b + braidSides, a, b + braidSides, a + braidSides);
    }
}
writeFileSync(destination, JSON.stringify({ joints, positions, colors, textiles, triangles, influences, strengths }));
console.log(`${positions.length / 3} vertices, ${triangles.length / 3} triangles, ${joints.length} joints`);
