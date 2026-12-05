import { useRef, useState, useEffect } from "react";
import { bounded, moveGroup, spotBounds, WIDTH, HEIGHT } from "../geometry";
export default function ParkingCanvas({
    spots,
    selectedKeys,
    onSelect,
    editing,
    onMove,
    zoom,
    fitVersion,
    arrows,
    arrowKey,
    onSelectArrow,
    onMoveArrow
}) {
    const svg = useRef(null),
        viewport = useRef(null),
        drag = useRef(null),
        pan = useRef(null);
    function point(event) {
        return new DOMPoint(event.clientX, event.clientY).matrixTransform(
            svg.current.getScreenCTM().inverse()
        );
    }
    const [size, setSize] = useState({ width: 800, height: 600 });
    const [center, setCenter] = useState(null);
    const [bounds, setBounds] = useState(() => spotBounds([...spots, ...arrows]));
    const currentSpots = useRef(spots);
    currentSpots.current = [...spots, ...arrows];
    useEffect(() => {
        const observer = new ResizeObserver(([entry]) =>
            setSize({ width: entry.contentRect.width, height: entry.contentRect.height })
        );
        observer.observe(viewport.current);
        return () => observer.disconnect();
    }, []);
    useEffect(() => {
        setBounds(spotBounds(currentSpots.current));
        setCenter(null);
    }, [fitVersion]);
    const scale =
        (Math.min(
            2,
            size.width / Math.max(240, bounds.right - bounds.left + 120),
            size.height / Math.max(200, bounds.bottom - bounds.top + 120)
        ) *
            zoom) /
        100;
    const viewWidth = size.width / scale,
        viewHeight = size.height / scale;
    const cx = center?.x ?? (bounds.left + bounds.right) / 2;
    const cy = center?.y ?? (bounds.top + bounds.bottom) / 2;
    function startPan(event) {
        if (event.button !== 0) return;
        pan.current = { x: event.clientX, y: event.clientY, cx, cy };
        event.currentTarget.setPointerCapture(event.pointerId);
    }
    function movePan(event) {
        if (!pan.current) return;
        setCenter({
            x: pan.current.cx - (event.clientX - pan.current.x) / scale,
            y: pan.current.cy - (event.clientY - pan.current.y) / scale
        });
    }
    function down(event, spot) {
        if (event.button !== 0) return;
        event.stopPropagation();
        const additive = editing && (event.ctrlKey || event.metaKey || event.shiftKey);
        const keys = additive
            ? selectedKeys.includes(spot.key)
                ? selectedKeys.filter((k) => k !== spot.key)
                : [...selectedKeys, spot.key]
            : editing && selectedKeys.includes(spot.key)
              ? selectedKeys
              : [spot.key];
        onSelect(keys);
        if (!editing || !keys.includes(spot.key)) return;
        drag.current = { start: point(event), spots: spots.filter((s) => keys.includes(s.key)) };
        event.currentTarget.setPointerCapture(event.pointerId);
    }
    function move(event) {
        if (!drag.current) return;
        const p = point(event),
            d = drag.current;
        if (d.arrow) {
            onMoveArrow(
                d.arrow.key,
                bounded({ ...d.arrow, x: d.arrow.x + p.x - d.start.x, y: d.arrow.y + p.y - d.start.y })
            );
            return;
        }
        onMove(moveGroup(d.spots, Math.round(p.x - d.start.x), Math.round(p.y - d.start.y)));
    }
    function key(event, spot) {
        if (event.key === "Enter" || event.key === " ") {
            event.preventDefault();
            onSelect(
                editing && (event.ctrlKey || event.metaKey || event.shiftKey)
                    ? selectedKeys.includes(spot.key)
                        ? selectedKeys.filter((k) => k !== spot.key)
                        : [...selectedKeys, spot.key]
                    : [spot.key]
            );
            return;
        }
        if (!editing) return;
        const directions = {
            ArrowLeft: [-10, 0],
            ArrowRight: [10, 0],
            ArrowUp: [0, -10],
            ArrowDown: [0, 10]
        };
        if (directions[event.key]) {
            event.preventDefault();
            const group = selectedKeys.includes(spot.key)
                ? spots.filter((s) => selectedKeys.includes(s.key))
                : [spot];
            onMove(moveGroup(group, ...directions[event.key]));
        }
    }
    return (
        <div className="plan-viewport" ref={viewport}>
            <svg
                ref={svg}
                role="group"
                aria-label="Parkavimo aikštelės planas"
                className="parking-canvas"
                onPointerDown={startPan}
                onPointerMove={movePan}
                onPointerUp={() => {
                    pan.current = null;
                }}
                onPointerCancel={() => {
                    pan.current = null;
                }}
                viewBox={[cx - viewWidth / 2, cy - viewHeight / 2, viewWidth, viewHeight].join(" ")}
                style={{ width: "100%", height: "100%" }}
            >
                <defs>
                    <pattern id="grid" width="40" height="40" patternUnits="userSpaceOnUse">
                        <circle cx="1" cy="1" r="1.3" fill="#cbd7d9" />
                    </pattern>
                </defs>
                <rect width={WIDTH} height={HEIGHT} rx="10" fill="#f1f5f4" />
                <rect width={WIDTH} height={HEIGHT} fill="url(#grid)" />
                {spots.map((spot) => (
                    <g
                        key={spot.key}
                        role="button"
                        tabIndex="0"
                        aria-pressed={selectedKeys.includes(spot.key)}
                        aria-label={
                            "Vieta " +
                            spot.number +
                            ", " +
                            (!spot.isReservable ? "uždaryta" : spot.isAvailable ? "laisva" : "užimta")
                        }
                        className={
                            "plan-spot " +
                            (!spot.isReservable ? "closed" : spot.isAvailable ? "available" : "occupied") +
                            (selectedKeys.includes(spot.key) ? " selected" : "")
                        }
                        transform={"translate(" + spot.x + " " + spot.y + ") rotate(" + spot.rotation + ")"}
                        onPointerDown={(e) => down(e, spot)}
                        onPointerMove={move}
                        onPointerUp={() => {
                            drag.current = null;
                        }}
                        onPointerCancel={() => {
                            drag.current = null;
                        }}
                        onKeyDown={(e) => key(e, spot)}
                    >
                        <rect x="-24" y="-40" width="48" height="80" rx="5" />
                        <path d="M -17 -31 L 17 -31" />
                        <text textAnchor="middle" dominantBaseline="middle" fontSize="12" fontWeight="700">
                            {spot.number}
                        </text>
                        {!spot.isReservable && (
                            <text textAnchor="middle" y="25" fontSize="18">
                                ×
                            </text>
                        )}
                    </g>
                ))}
                {arrows.map((arrow) => (
                    <g
                        key={arrow.key}
                        role={editing ? "button" : "img"}
                        tabIndex={editing ? 0 : undefined}
                        aria-label={arrow.kind === "Entry" ? "Įvažiavimo rodyklė" : "Išvažiavimo rodyklė"}
                        transform={
                            "translate(" + arrow.x + " " + arrow.y + ") rotate(" + arrow.rotation + ")"
                        }
                        onPointerDown={(e) => {
                            if (e.button !== 0) return;
                            e.stopPropagation();
                            if (!editing) return;
                            onSelectArrow(arrow.key);
                            drag.current = { start: point(e), arrow };
                            e.currentTarget.setPointerCapture(e.pointerId);
                        }}
                        onPointerMove={move}
                        onPointerUp={() => {
                            drag.current = null;
                        }}
                        onPointerCancel={() => {
                            drag.current = null;
                        }}
                        onKeyDown={(e) => {
                            if (editing && (e.key === "Enter" || e.key === " ")) {
                                e.preventDefault();
                                onSelectArrow(arrow.key);
                            }
                        }}
                        style={{ cursor: editing ? "grab" : "default" }}
                    >
                        <rect
                            x="-24"
                            y="-40"
                            width="48"
                            height="80"
                            rx="8"
                            fill={arrowKey === arrow.key ? "#d2efea" : "transparent"}
                            stroke={arrowKey === arrow.key ? "#087f72" : "none"}
                        />
                        <path
                            d="M -9 34 L -9 -6 L -21 -6 L 0 -35 L 21 -6 L 9 -6 L 9 34 Z"
                            fill={arrow.kind === "Entry" ? "#087f72" : "#bd641e"}
                        />
                    </g>
                ))}
                {!spots.length && !arrows.length && (
                    <text x={WIDTH / 2} y={HEIGHT / 2} textAnchor="middle" fill="#667b86" fontSize="30">
                        {editing ? "Pridėkite pirmą vietą" : "Aikštelės planas dar tuščias"}
                    </text>
                )}
            </svg>
        </div>
    );
}
