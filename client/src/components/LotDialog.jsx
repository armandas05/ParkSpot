import { useEffect, useState } from "react";
import Modal from "./Modal";
import ParkingCanvas from "./ParkingCanvas";
import OccupancyCalendar from "./OccupancyCalendar";
import { api } from "../api";
import { newSpot, bounded, alignSpots, spaceSpots } from "../geometry";
export default function LotDialog({ lot, manager, onClose, onChange }) {
    const [layout, setLayout] = useState(null),
        [spots, setSpots] = useState([]),
        [arrows, setArrows] = useState([]),
        [arrowKey, setArrowKey] = useState(null),
        [selectedKeys, setSelectedKeys] = useState([]),
        [fitVersion, setFitVersion] = useState(0),
        [editing, setEditing] = useState(false),
        [error, setError] = useState(""),
        [busy, setBusy] = useState(false),
        [zoom, setZoom] = useState(100),
        [limit, setLimit] = useState(""),
        [message, setMessage] = useState(""),
        [count, setCount] = useState(1),
        [gap, setGap] = useState(10);
    async function load() {
        const data = await api("/lots/" + lot.id + "/layout");
        setLayout(data);
        setArrows((data.arrows ?? []).map((a) => ({ ...a, key: crypto.randomUUID() })));
        setArrowKey(null);
        setSpots(data.spots.map((s) => ({ ...s, key: String(s.id) })));
        setLimit(data.maxReservationMinutes ?? "");
        return data;
    }
    useEffect(() => {
        load().catch((e) => setError(e.message));
    }, [lot.id]);
    useEffect(() => {
        if (!editing) return;
        function warn(e) {
            e.preventDefault();
            e.returnValue = "";
        }
        window.addEventListener("beforeunload", warn);
        return () => window.removeEventListener("beforeunload", warn);
    }, [editing]);
    const selected = spots.find((s) => selectedKeys.includes(s.key));
    const selectedArrow = arrows.find((a) => a.key === arrowKey);
    function selectSpots(keys) {
        setSelectedKeys(keys);
        setArrowKey(null);
    }
    function selectArrow(key) {
        setArrowKey(key);
        setSelectedKeys([]);
    }
    function moveArrow(key, next) {
        setArrows((previous) => previous.map((a) => (a.key === key ? next : a)));
    }
    function addArrow(kind) {
        if (arrows.length >= 100) {
            setError("Plane gali būti iki 100 rodyklių.");
            return;
        }
        const arrow = {
            key: crypto.randomUUID(),
            kind,
            x: spots[0]?.x ?? 100,
            y: (spots[0]?.y ?? 100) + 120,
            rotation: 0
        };
        setArrows([...arrows, bounded(arrow)]);
        selectArrow(arrow.key);
        setZoom(100);
        setFitVersion((v) => v + 1);
    }
    function align(direction) {
        try {
            setSpots(alignSpots(spots, selectedKeys, direction));
            setError("");
        } catch (e) {
            setError(e.message);
        }
    }
    function applySpacing(direction) {
        try {
            setSpots(spaceSpots(spots, selectedKeys, direction, gap === "" ? NaN : Number(gap)));
            setError("");
        } catch (e) {
            setError(e.message);
        }
    }
    function close() {
        if (busy) return;
        if (!editing || confirm("Atmesti neišsaugotus plano pakeitimus?")) onClose();
    }
    function move(key, next) {
        setSpots((previous) => previous.map((s) => (s.key === key ? next : s)));
    }
    function moveSelected(updates) {
        const byKey = new Map(updates.map((s) => [s.key, s]));
        setSpots((previous) => previous.map((s) => byKey.get(s.key) ?? s));
    }
    function add() {
        try {
            const next = [...spots];
            for (let i = 0; i < Number(count); i++) next.push(newSpot(next));
            setSpots(next);
            selectSpots(next.slice(spots.length).map((s) => s.key));
            setZoom(100);
            setFitVersion((v) => v + 1);
            setError("");
        } catch (e) {
            setError(e.message);
        }
    }
    async function save() {
        setBusy(true);
        setError("");
        try {
            await api("/lots/" + lot.id + "/layout", "PUT", {
                version: layout.version,
                arrows: arrows.map(({ kind, x, y, rotation }) => ({ kind, x, y, rotation })),
                spots: spots.map(({ id, x, y, rotation, isReservable }) => ({
                    id,
                    x,
                    y,
                    rotation,
                    isReservable
                }))
            });
            await load();
            setEditing(false);
            setSelectedKeys([]);
            setMessage("Aikštelės planas išsaugotas.");
            onChange();
        } catch (e) {
            setError(e.message);
        } finally {
            setBusy(false);
        }
    }
    async function discard() {
        setBusy(true);
        try {
            await load();
            setEditing(false);
            setSelectedKeys([]);
            setError("");
        } catch (e) {
            setError(e.message);
        } finally {
            setBusy(false);
        }
    }
    async function saveLimit(e) {
        e.preventDefault();
        setBusy(true);
        try {
            await api("/manager/lots/" + lot.id + "/reservation-limit", "PUT", {
                maxReservationMinutes: limit === "" ? null : Number(limit)
            });
            await load();
            setMessage("Aikštelės riba išsaugota.");
            onChange();
        } catch (e) {
            setError(e.message);
        } finally {
            setBusy(false);
        }
    }
    function reserved() {
        setMessage("Rezervacija sukurta. Ją rasite savo rezervacijų sąraše.");
        load().catch((e) => setError(e.message));
        onChange();
    }
    return (
        <Modal title={lot.name} onClose={close} wide>
            <div className="plan-toolbar">
                <span className="muted">
                    {lot.address} · {spots.length} vietų
                </span>
                <div className="toolbar-actions">
                    <button
                        aria-label="Atitolinti planą"
                        disabled={zoom <= 25}
                        onClick={() => setZoom(Math.max(25, zoom - 25))}
                    >
                        −
                    </button>
                    <span>{zoom}%</span>
                    <button
                        aria-label="Priartinti planą"
                        disabled={zoom >= 500}
                        onClick={() => setZoom(Math.min(500, zoom + 50))}
                    >
                        +
                    </button>
                    <button
                        onClick={() => {
                            setZoom(100);
                            setFitVersion((v) => v + 1);
                        }}
                    >
                        Sutalpinti
                    </button>
                    {manager &&
                        (!editing ? (
                            <button
                                className="primary"
                                disabled={!layout || busy}
                                onClick={() => {
                                    setEditing(true);
                                    setMessage("");
                                }}
                            >
                                Redaguoti planą
                            </button>
                        ) : (
                            <>
                                <button className="secondary" disabled={busy} onClick={discard}>
                                    Atmesti
                                </button>
                                <button className="primary" disabled={busy} onClick={save}>
                                    {busy ? "Saugoma…" : "Išsaugoti planą"}
                                </button>
                            </>
                        ))}
                </div>
            </div>
            {error && (
                <p className="error banner" role="alert">
                    {error}
                </p>
            )}
            {message && (
                <p className="notice banner" role="status">
                    {message}
                </p>
            )}
            <div className="plan-workspace">
                <section className="plan-area">
                    {layout ? (
                        <ParkingCanvas
                            spots={spots}
                            selectedKeys={selectedKeys}
                            onSelect={selectSpots}
                            arrows={arrows}
                            arrowKey={arrowKey}
                            onSelectArrow={selectArrow}
                            onMoveArrow={moveArrow}
                            editing={editing && !busy}
                            onMove={moveSelected}
                            fitVersion={fitVersion}
                            zoom={zoom}
                        />
                    ) : (
                        <p>Kraunamas planas…</p>
                    )}
                    <div className="plan-legend">
                        <span>
                            <i className="dot available" />
                            Laisva dabar
                        </span>
                        <span>
                            <i className="dot occupied" />
                            Užimta dabar
                        </span>
                        <span>
                            <i className="dot closed" />
                            Uždaryta
                        </span>
                        <span style={{ color: "#087f72" }}>↑ Įvažiavimas</span>
                        <span style={{ color: "#bd641e" }}>↑ Išvažiavimas</span>
                        <span className="muted">
                            {editing
                                ? "Ctrl / Shift + paspaudimas – kelių vietų pasirinkimas. Tempiant juda visos pasirinktos vietos."
                                : "Pasirinkite vietą jos kalendoriui."}
                        </span>
                    </div>
                </section>
                <aside className="plan-sidebar">
                    {editing ? (
                        <>
                            <span className="eyebrow">PLANO REDAKTORIUS</span>
                            <h3>Vietų išdėstymas</h3>
                            <p className="muted">
                                Visos vietos vienodo dydžio. Pakeitimai įsigalios tik išsaugojus.
                            </p>
                            <div className="add-spots">
                                <label>
                                    Kiekis
                                    <input
                                        aria-label="Pridedamų vietų kiekis"
                                        type="number"
                                        min="1"
                                        max="100"
                                        value={count}
                                        onChange={(e) => setCount(e.target.value)}
                                    />
                                </label>
                                <button
                                    className="primary"
                                    disabled={
                                        busy || count < 1 || count > 100 || !Number.isInteger(Number(count))
                                    }
                                    onClick={add}
                                >
                                    + Pridėti vietas
                                </button>
                            </div>
                            <div className="toolbar-actions">
                                <button onClick={() => selectSpots(spots.map((s) => s.key))}>
                                    Pasirinkti visas
                                </button>
                                <button onClick={() => setSelectedKeys([])}>Atžymėti</button>
                            </div>
                            <div className="toolbar-actions">
                                <button onClick={() => addArrow("Entry")}>+ Įvažiavimas</button>
                                <button onClick={() => addArrow("Exit")}>+ Išvažiavimas</button>
                            </div>
                            {selectedKeys.length > 1 && (
                                <div className="spot-editor">
                                    <strong>Sulygiuoti pasirinktas vietas</strong>
                                    <button onClick={() => align("horizontal")}>Horizontaliai</button>
                                    <button onClick={() => align("vertical")}>Vertikaliai</button>
                                    <small>Lygiuojami vietų centrai. Tarpai ir pasukimas nekeičiami.</small>
                                    <label>
                                        Tarpas tarp vietų (plano vienetais)
                                        <input
                                            type="number"
                                            min="0"
                                            step="any"
                                            value={gap}
                                            onChange={(e) => setGap(e.target.value)}
                                        />
                                    </label>
                                    <button
                                        disabled={
                                            busy ||
                                            gap === "" ||
                                            !Number.isFinite(Number(gap)) ||
                                            Number(gap) < 0
                                        }
                                        onClick={() => applySpacing("horizontal")}
                                    >
                                        Taikyti tarpą horizontaliai
                                    </button>
                                    <button
                                        disabled={
                                            busy ||
                                            gap === "" ||
                                            !Number.isFinite(Number(gap)) ||
                                            Number(gap) < 0
                                        }
                                        onClick={() => applySpacing("vertical")}
                                    >
                                        Taikyti tarpą vertikaliai
                                    </button>
                                    <small>
                                        Tarpas tarp kraštų pasirinkta kryptimi. Pirma vieta iš kairės arba
                                        viršaus lieka vietoje; pasukimas nesikeičia.
                                    </small>
                                </div>
                            )}
                            {selectedArrow && (
                                <div className="spot-editor">
                                    <h4>{selectedArrow.kind === "Entry" ? "Įvažiavimas" : "Išvažiavimas"}</h4>
                                    <label>
                                        Pasukimo kampas (°)
                                        <input
                                            type="number"
                                            min="0"
                                            max="360"
                                            step="any"
                                            value={selectedArrow.rotation}
                                            onChange={(e) => {
                                                if (
                                                    e.target.value !== "" &&
                                                    Number.isFinite(e.target.valueAsNumber)
                                                )
                                                    moveArrow(
                                                        arrowKey,
                                                        bounded({
                                                            ...selectedArrow,
                                                            rotation:
                                                                ((e.target.valueAsNumber % 360) + 360) % 360
                                                        })
                                                    );
                                            }}
                                        />
                                    </label>
                                    <input
                                        aria-label="Sukti rodyklę"
                                        type="range"
                                        min="0"
                                        max="359"
                                        step="1"
                                        value={selectedArrow.rotation}
                                        onChange={(e) =>
                                            moveArrow(
                                                arrowKey,
                                                bounded({
                                                    ...selectedArrow,
                                                    rotation: Number(e.target.value)
                                                })
                                            )
                                        }
                                    />
                                    <button
                                        className="danger"
                                        onClick={() => {
                                            setArrows(arrows.filter((a) => a.key !== arrowKey));
                                            setArrowKey(null);
                                        }}
                                    >
                                        Pašalinti rodyklę
                                    </button>
                                </div>
                            )}
                            {selected ? (
                                <div className="spot-editor">
                                    <h4>
                                        {selectedKeys.length > 1
                                            ? "Pasirinkta vietų: " + selectedKeys.length
                                            : selected.number}
                                    </h4>
                                    {selectedKeys.length === 1 && (
                                        <>
                                            <div className="rotate-buttons">
                                                <button
                                                    onClick={() =>
                                                        move(
                                                            selected.key,
                                                            bounded({
                                                                ...selected,
                                                                rotation: (selected.rotation + 345) % 360
                                                            })
                                                        )
                                                    }
                                                >
                                                    ↶ −15°
                                                </button>
                                                <strong>{selected.rotation}°</strong>
                                                <button
                                                    onClick={() =>
                                                        move(
                                                            selected.key,
                                                            bounded({
                                                                ...selected,
                                                                rotation: (selected.rotation + 15) % 360
                                                            })
                                                        )
                                                    }
                                                >
                                                    ↷ +15°
                                                </button>
                                            </div>
                                            <label className="checkbox">
                                                <input
                                                    type="checkbox"
                                                    checked={selected.isReservable}
                                                    onChange={(e) =>
                                                        move(selected.key, {
                                                            ...selected,
                                                            isReservable: e.target.checked
                                                        })
                                                    }
                                                />
                                                Atvira rezervacijoms
                                            </label>
                                        </>
                                    )}
                                    <button
                                        className="danger full"
                                        disabled={busy}
                                        onClick={() => {
                                            setSpots(spots.filter((s) => !selectedKeys.includes(s.key)));
                                            setSelectedKeys([]);
                                        }}
                                    >
                                        Pašalinti pasirinktas vietas
                                    </button>
                                    <small className="muted">
                                        Vietos su aktyviomis ar būsimomis rezervacijomis pašalinti negalima.
                                        Serveris patikrins išsaugant.
                                    </small>
                                </div>
                            ) : (
                                <div className="empty compact">Pasirinkite vietą plane.</div>
                            )}
                        </>
                    ) : manager ? (
                        <>
                            <span className="eyebrow">AIKŠTELĖS NUSTATYMAI</span>
                            <h3>Rezervavimo trukmė</h3>
                            <p>
                                Galiojanti riba:{" "}
                                <strong>{layout?.effectiveMaxReservationMinutes} min.</strong>
                            </p>
                            <form onSubmit={saveLimit}>
                                <label>
                                    Atskira riba minutėmis
                                    <input
                                        type="number"
                                        min="1"
                                        max="10080"
                                        step="1"
                                        value={limit}
                                        placeholder="Organizacijos numatytoji"
                                        onChange={(e) => setLimit(e.target.value)}
                                    />
                                </label>
                                <p className="muted">
                                    Tuščias laukas – organizacijos nustatymas. Esamos rezervacijos nesikeičia.
                                </p>
                                <button className="secondary full" disabled={busy || !layout}>
                                    Išsaugoti ribą
                                </button>
                            </form>
                            {selected && (
                                <p className="notice">
                                    Pasirinkta {selected.number}. Vietą perkelti, pasukti ar uždaryti galite
                                    redagavimo režime.
                                </p>
                            )}
                        </>
                    ) : selected ? (
                        <OccupancyCalendar
                            key={selected.id}
                            lotId={lot.id}
                            spot={selected}
                            maxMinutes={layout.effectiveMaxReservationMinutes}
                            onReserved={reserved}
                            onAttempt={() => setMessage("")}
                        />
                    ) : (
                        <div className="choose-hint">
                            <span>↖</span>
                            <h3>Kur norėtum sustoti?</h3>
                            <p>
                                Pasirink vietą plane. Čia matysi jos užimtumo kalendorių ir galėsi rezervuoti
                                laiką.
                            </p>
                        </div>
                    )}
                </aside>
            </div>
        </Modal>
    );
}
