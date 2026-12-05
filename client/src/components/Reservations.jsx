import { useState, useEffect } from "react";
import { api, formatDate, utc } from "../api";
export default function Reservations({ manager, revision, onChange }) {
    const [page, setPage] = useState(1),
        [data, setData] = useState(null),
        [error, setError] = useState(""),
        [busy, setBusy] = useState(false);
    useEffect(() => {
        const abort = new AbortController();
        setError("");
        api("/reservations?page=" + page, "GET", undefined, abort.signal)
            .then(setData)
            .catch((e) => {
                if (e.name !== "AbortError") setError(e.message);
            });
        return () => abort.abort();
    }, [page, revision]);
    async function cancel(id) {
        setBusy(true);
        try {
            await api("/reservations/" + id + "/cancel", "POST");
            onChange();
        } catch (e) {
            setError(e.message);
        } finally {
            setBusy(false);
        }
    }
    return (
        <section className="reservations-section">
            <div className="section-title">
                <div>
                    <span className="eyebrow">REZERVACIJOS</span>
                    <h2>{manager ? "Organizacijos rezervacijos" : "Mano rezervacijos"}</h2>
                </div>
                <button className="secondary" onClick={onChange}>
                    Atnaujinti
                </button>
            </div>
            {error && (
                <p className="error" role="alert">
                    {error}
                </p>
            )}
            {!data ? (
                <p>Kraunama…</p>
            ) : !data.items.length ? (
                <div className="empty">Rezervacijų dar nėra.</div>
            ) : (
                <div className="reservation-list">
                    {data.items.map((r) => {
                        const ended = utc(r.endTime) <= new Date();
                        return (
                            <article key={r.reservationId}>
                                <div className="reservation-number">{r.spotNumber}</div>
                                <div className="grow">
                                    <strong>{r.lotName}</strong>
                                    <p>
                                        {formatDate(r.startTime)} – {formatDate(r.endTime)}
                                    </p>
                                    {manager && <small>{r.reservationId}</small>}
                                </div>
                                <span className="badge">
                                    {r.cancelled ? "Atšaukta" : ended ? "Pasibaigusi" : "Aktyvi"}
                                </span>
                                {!r.cancelled && !ended && (
                                    <button
                                        disabled={busy}
                                        className="secondary"
                                        onClick={() => cancel(r.reservationId)}
                                    >
                                        Atšaukti
                                    </button>
                                )}
                            </article>
                        );
                    })}
                </div>
            )}
            <div className="pagination">
                <button disabled={page <= 1} onClick={() => setPage(page - 1)}>
                    ←
                </button>
                <span>
                    {page} / {Math.max(1, Math.ceil((data?.total || 0) / 30))}
                </span>
                <button disabled={page * 30 >= (data?.total || 0)} onClick={() => setPage(page + 1)}>
                    →
                </button>
            </div>
        </section>
    );
}
