export const WIDTH = 2400,
    HEIGHT = 1600,
    SPOT_WIDTH = 48,
    SPOT_HEIGHT = 80;
export function bounded(spot) {
    const rad = (spot.rotation * Math.PI) / 180;
    const hx = Math.abs(Math.cos(rad)) * 24 + Math.abs(Math.sin(rad)) * 40;
    const hy = Math.abs(Math.sin(rad)) * 24 + Math.abs(Math.cos(rad)) * 40;
    return {
        ...spot,
        x: Math.max(hx, Math.min(WIDTH - hx, spot.x)),
        y: Math.max(hy, Math.min(HEIGHT - hy, spot.y))
    };
}
function overlaps(a, b) {
    const ar = (a.rotation * Math.PI) / 180,
        br = (b.rotation * Math.PI) / 180;
    return [ar, ar + Math.PI / 2, br, br + Math.PI / 2].every((axis) => {
        const distance = Math.abs((a.x - b.x) * Math.cos(axis) + (a.y - b.y) * Math.sin(axis));
        return (
            distance <
            24 * Math.abs(Math.cos(ar - axis)) +
                40 * Math.abs(Math.sin(ar - axis)) +
                24 * Math.abs(Math.cos(br - axis)) +
                40 * Math.abs(Math.sin(br - axis)) -
                0.001
        );
    });
}
export function newSpot(spots) {
    if (spots.length >= 640) throw new Error("Plane gali būti iki 640 vietų.");
    for (let row = 0; row < 16; row++)
        for (let col = 0; col < 40; col++) {
            const spot = {
                id: null,
                key: crypto.randomUUID(),
                number: "Nauja",
                x: 30 + col * 59,
                y: 50 + row * 96,
                rotation: 0,
                isReservable: true,
                isAvailable: true
            };
            if (spots.every((s) => !overlaps(spot, s))) return spot;
        }
    throw new Error("Plane nebeliko laisvos vietos. Perstumdykite esamas vietas.");
}

export function spotBounds(spots) {
    if (!spots.length) return { left: 0, top: 0, right: WIDTH, bottom: HEIGHT };
    const boxes = spots.map((spot) => {
        const angle = (spot.rotation * Math.PI) / 180;
        const hx = Math.abs(Math.cos(angle)) * 24 + Math.abs(Math.sin(angle)) * 40;
        const hy = Math.abs(Math.sin(angle)) * 24 + Math.abs(Math.cos(angle)) * 40;
        return { left: spot.x - hx, right: spot.x + hx, top: spot.y - hy, bottom: spot.y + hy };
    });
    return {
        left: Math.min(...boxes.map((b) => b.left)),
        right: Math.max(...boxes.map((b) => b.right)),
        top: Math.min(...boxes.map((b) => b.top)),
        bottom: Math.max(...boxes.map((b) => b.bottom))
    };
}
export function moveGroup(spots, dx, dy) {
    if (!spots.length) return [];
    const bounds = spotBounds(spots);
    dx = Math.max(-bounds.left, Math.min(WIDTH - bounds.right, dx));
    dy = Math.max(-bounds.top, Math.min(HEIGHT - bounds.bottom, dy));
    return spots.map((spot) => ({ ...spot, x: spot.x + dx, y: spot.y + dy }));
}

export function alignSpots(spots, keys, direction) {
    const group = spots.filter((s) => keys.includes(s.key));
    if (group.length < 2) return spots;
    const axis = direction === "horizontal" ? "y" : "x";
    const target = group.reduce((sum, s) => sum + s[axis], 0) / group.length;
    const result = spots.map((s) => (keys.includes(s.key) ? { ...s, [axis]: target } : s));
    return validateArrangement(result);
}

function validateArrangement(result) {
    for (const spot of result) {
        const box = spotBounds([spot]);
        if (box.left < 0 || box.top < 0 || box.right > WIDTH || box.bottom > HEIGHT)
            throw new Error("Vietos netilptų plane. Patraukite jas nuo krašto.");
    }
    for (let i = 0; i < result.length; i++)
        for (let j = i + 1; j < result.length; j++)
            if (overlaps(result[i], result[j]))
                throw new Error("Vietos persidengtų. Pirmiausia palikite daugiau tarpo.");
    return result;
}

export function spaceSpots(spots, keys, direction, gap) {
    if (!Number.isFinite(gap) || gap < 0) throw new Error("Įveskite neneigiamą tarpą.");
    const axis = direction === "horizontal" ? "x" : "y";
    const group = spots.filter((s) => keys.includes(s.key)).sort((a, b) => a[axis] - b[axis]);
    if (group.length < 2) return spots;
    const updates = new Map([[group[0].key, group[0]]]);
    let previous = group[0];
    for (const spot of group.slice(1)) {
        const before = spotBounds([previous]),
            current = spotBounds([spot]);
        const coordinate =
            axis === "x"
                ? before.right + gap + (current.right - current.left) / 2
                : before.bottom + gap + (current.bottom - current.top) / 2;
        previous = { ...spot, [axis]: coordinate };
        updates.set(spot.key, previous);
    }
    const result = spots.map((s) => updates.get(s.key) ?? s);
    validateArrangement(result);
    return result;
}
