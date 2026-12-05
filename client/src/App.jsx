import { useState, useEffect } from "react";
import { api } from "./api";
import Auth from "./components/Auth";
import Modal from "./components/Modal";
import LotDialog from "./components/LotDialog";
import Reservations from "./components/Reservations";
import Settings from "./components/Settings";
export default function App() {
    const [user, setUser] = useState(null),
        [loading, setLoading] = useState(true),
        [lots, setLots] = useState([]),
        [error, setError] = useState(""),
        [selected, setSelected] = useState(null),
        [settings, setSettings] = useState(false),
        [creating, setCreating] = useState(false),
        [revision, setRevision] = useState(0),
        [busy, setBusy] = useState(false);
    const manager = user?.role === "Manager";
    async function session() {
        try {
            setUser(await api("/auth/me"));
        } catch {
            setUser(null);
        } finally {
            setLoading(false);
        }
    }
    useEffect(() => {
        session();
    }, []);
    useEffect(() => {
        if (!user) return;
        const abort = new AbortController();
        api("/lots", "GET", undefined, abort.signal)
            .then(setLots)
            .catch((e) => {
                if (e.name !== "AbortError") setError(e.message);
            });
        return () => abort.abort();
    }, [user, revision]);
    function refresh() {
        setRevision((v) => v + 1);
    }
    async function logout() {
        try {
            await api("/auth/logout", "POST");
            setUser(null);
            setLots([]);
            setError("");
            setSelected(null);
        } catch (e) {
            setError(e.message);
        }
    }
    async function createLot(e) {
        e.preventDefault();
        const body = Object.fromEntries(new FormData(e.currentTarget));
        setBusy(true);
        setError("");
        try {
            const result = await api("/manager/lots", "POST", body);
            refresh();
            setCreating(false);
            setSelected(result);
        } catch (e) {
            setError(e.message);
        } finally {
            setBusy(false);
        }
    }
    return (
        <>
            <header className="site-header">
                <a className="brand" href="/" aria-label="ParkSpot pradžia">
                    <span className="brand-icon">P</span>Park<span>Spot</span>
                    <span className="brand-dot">•</span>
                </a>
                <nav>
                    {user ? (
                        <>
                            <span className="user-name">{user.name}</span>
                            {manager && (
                                <button className="text-button" onClick={() => setSettings(true)}>
                                    Nustatymai
                                </button>
                            )}
                            <button className="secondary" onClick={logout}>
                                Atsijungti
                            </button>
                        </>
                    ) : (
                        <span className="muted">Vieta tavo planams.</span>
                    )}
                </nav>
            </header>
            {loading ? (
                <main>
                    <p>Kraunama…</p>
                </main>
            ) : !user ? (
                <Auth onLogin={session} />
            ) : (
                <main className="dashboard">
                    <section className="dashboard-heading">
                        <div>
                            <span className="eyebrow">
                                {manager ? "ADMINISTRAVIMAS" : "PARKAVIMAS BE SPĖLIONIŲ"}
                            </span>
                            <h1>{manager ? "Tavo aikštelės." : "Rask savo vietą."}</h1>
                            <p className="muted">
                                {manager
                                    ? "Sukurk planą. Sudėliok vietas. Valdyk rezervacijas."
                                    : "Pasirink aikštelę ir apžiūrėk jos planą prieš atvykdamas."}
                            </p>
                        </div>
                        {manager && (
                            <button
                                className="primary"
                                onClick={() => {
                                    setError("");
                                    setCreating(true);
                                }}
                            >
                                + Nauja aikštelė
                            </button>
                        )}
                    </section>
                    {error && !creating && (
                        <p role="alert" className="error">
                            {error}
                        </p>
                    )}
                    <section className="lot-grid" aria-label="Aikštelės">
                        {lots.map((lot, index) => (
                            <button className="lot-card" key={lot.id} onClick={() => setSelected(lot)}>
                                <div className={"lot-preview tone-" + (index % 3)} aria-hidden="true">
                                    <span className="preview-label">2D / PLANAS</span>
                                    <div className="preview-spots">
                                        {Array.from({ length: 8 }, (_, i) => (
                                            <i key={i} />
                                        ))}
                                    </div>
                                    <span className="card-arrow">↗</span>
                                </div>
                                <div className="lot-card-body">
                                    <span className="lot-index">
                                        AIKŠTELĖ {String(index + 1).padStart(2, "0")}
                                    </span>
                                    <h2>{lot.name}</h2>
                                    <p>{lot.address}</p>
                                    <div className="lot-card-footer">
                                        <span className="badge green">
                                            {lot.availableSpots ?? 0} laisvų dabar
                                        </span>
                                        <span>
                                            {lot.totalSpots ?? 0} vietų · iki{" "}
                                            {lot.effectiveMaxReservationMinutes} min.
                                        </span>
                                    </div>
                                </div>
                            </button>
                        ))}
                    </section>
                    {!lots.length && (
                        <div className="empty">
                            {manager
                                ? "Pradėkite sukurdami pirmą aikštelę."
                                : "Aikštelių dar nėra. Užsukite vėliau."}
                        </div>
                    )}
                    <Reservations manager={manager} revision={revision} onChange={refresh} />
                </main>
            )}
            <footer className="site-footer">
                <span>ParkSpot</span>
                <span>Mažiau paieškų. Daugiau laiko.</span>
            </footer>
            {selected && (
                <LotDialog
                    key={selected.id}
                    lot={selected}
                    manager={manager}
                    onClose={() => setSelected(null)}
                    onChange={refresh}
                />
            )}
            {settings && <Settings onClose={() => setSettings(false)} onSaved={refresh} />}
            {creating && (
                <Modal
                    title="Nauja aikštelė"
                    onClose={() => {
                        if (!busy) setCreating(false);
                    }}
                >
                    <form className="modal-body" onSubmit={createLot}>
                        <label>
                            Pavadinimas
                            <input name="name" required maxLength="120" autoFocus />
                        </label>
                        <label>
                            Adresas
                            <input name="address" required maxLength="240" />
                        </label>
                        <p className="muted">Sukūrę aikštelę, galėsite sudėlioti jos vietas plane.</p>
                        {error && (
                            <p className="error" role="alert">
                                {error}
                            </p>
                        )}
                        <button className="primary" disabled={busy}>
                            {busy ? "Kuriama…" : "Sukurti aikštelę"}
                        </button>
                    </form>
                </Modal>
            )}
        </>
    );
}
