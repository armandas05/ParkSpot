import { useState, useEffect } from "react";
import { api, utc, dateInput, dateTimeInput, nextStart } from "../api";
export default function OccupancyCalendar({ lotId, spot, maxMinutes, onReserved, onAttempt }) {
    const [today, setToday] = useState(dateInput(new Date()));
    const [day, setDay] = useState(dateInput(new Date())),
        [events, setEvents] = useState([]),
        [loaded, setLoaded] = useState(false),
        [calendarError, setCalendarError] = useState(""),
        [error, setError] = useState(""),
        [busy, setBusy] = useState(false),
        [revision, setRevision] = useState(0);
    const [start, setStart] = useState(dateTimeInput(nextStart())),
        [end, setEnd] = useState(
            dateTimeInput(new Date(nextStart().getTime() + Math.min(maxMinutes, 60) * 60000))
        );
    useEffect(() => {
        const timer = setInterval(() => setToday(dateInput(new Date())), 30000);
        return () => clearInterval(timer);
    }, []);
    useEffect(() => {
        setDay((previous) => (previous < today ? today : previous));
    }, [today]);
    const dayStart = new Date(day + "T00:00:00"),
        dayEnd = new Date(dayStart);
    dayEnd.setDate(dayEnd.getDate() + 1);
    useEffect(() => {
        const abort = new AbortController();
        setLoaded(false);
        setCalendarError("");
        setEvents([]);
        const from = new Date(day + "T00:00:00"),
            to = new Date(from);
        to.setDate(to.getDate() + 1);
        const query = new URLSearchParams({ start: from.toISOString(), end: to.toISOString() });
        api("/lots/" + lotId + "/spots/" + spot.id + "/occupancy?" + query, "GET", undefined, abort.signal)
            .then((rows) => {
                setEvents(rows);
                setLoaded(true);
            })
            .catch((e) => {
                if (e.name !== "AbortError") setCalendarError(e.message);
            });
        return () => abort.abort();
    }, [lotId, spot.id, day, revision]);
    function chooseTime(hour) {
        let date = new Date(day + "T" + String(hour).padStart(2, "0") + ":00:00");
        if (date < new Date()) date = nextStart();
        setStart(dateTimeInput(date));
        setEnd(dateTimeInput(new Date(date.getTime() + Math.min(maxMinutes, 60) * 60000)));
    }
    function changeDay(value) {
        if (value) setDay(value < today ? today : value);
    }
    async function reserve(e) {
        e.preventDefault();
        onAttempt();
        setError("");
        setBusy(true);
        try {
            await api("/reservations", "POST", {
                parkingSpotId: spot.id,
                start: new Date(start).toISOString(),
                end: new Date(end).toISOString()
            });
            setRevision((v) => v + 1);
            onReserved();
        } catch (e) {
            setError(e.message);
            setRevision((v) => v + 1);
        } finally {
            setBusy(false);
        }
    }
    const duration = (new Date(end) - new Date(start)) / 60000;
    return (
        <>
            <div className="selection-heading">
                <span className="eyebrow">PASIRINKTA VIETA</span>
                <h3>{spot.number}</h3>
                <span className={"badge " + (!spot.isReservable ? "" : "green")}>
                    {!spot.isReservable ? "Uždaryta naujoms rezervacijoms" : "Iki " + maxMinutes + " min."}
                </span>
            </div>
            <section className="calendar">
                <div className="calendar-title">
                    <strong>Užimtumo kalendorius</strong>
                    <small>Rodomi tik užimti laikotarpiai</small>
                </div>
                <div className="day-picker">
                    <button
                        aria-label="Ankstesnė diena"
                        disabled={day <= today}
                        onClick={() => {
                            const d = new Date(day + "T12:00:00");
                            d.setDate(d.getDate() - 1);
                            changeDay(dateInput(d));
                        }}
                    >
                        ‹
                    </button>
                    <input
                        aria-label="Kalendoriaus diena"
                        min={today}
                        type="date"
                        value={day}
                        onChange={(e) => changeDay(e.target.value)}
                    />
                    <button
                        aria-label="Kita diena"
                        onClick={() => {
                            const d = new Date(day + "T12:00:00");
                            d.setDate(d.getDate() + 1);
                            changeDay(dateInput(d));
                        }}
                    >
                        ›
                    </button>
                </div>
                {!loaded ? (
                    <p className="muted">{calendarError || "Kraunamas kalendorius…"}</p>
                ) : (
                    <>
                        <div className="calendar-scroll">
                            <div className="day-timeline">
                                {Array.from({ length: 24 }, (_, hour) => (
                                    <button
                                        type="button"
                                        className="hour-row"
                                        key={hour}
                                        onClick={() => chooseTime(hour)}
                                        aria-label={"Pasirinkti " + hour + ":00"}
                                    >
                                        <span>{String(hour).padStart(2, "0")}:00</span>
                                    </button>
                                ))}
                                {events.map((event, index) => {
                                    const from = utc(event.startTime),
                                        to = utc(event.endTime),
                                        total = dayEnd - dayStart;
                                    return (
                                        <div
                                            key={index}
                                            className="busy-period"
                                            style={{
                                                top: ((from - dayStart) / total) * 100 + "%",
                                                height: Math.max(1, ((to - from) / total) * 100) + "%"
                                            }}
                                            title={
                                                from.toLocaleTimeString("lt-LT", {
                                                    hour: "2-digit",
                                                    minute: "2-digit"
                                                }) +
                                                " – " +
                                                to.toLocaleTimeString("lt-LT", {
                                                    hour: "2-digit",
                                                    minute: "2-digit"
                                                })
                                            }
                                        >
                                            <strong>Užimta</strong>
                                            <small>
                                                {from.toLocaleTimeString("lt-LT", {
                                                    hour: "2-digit",
                                                    minute: "2-digit"
                                                })}
                                                –
                                                {to.toLocaleTimeString("lt-LT", {
                                                    hour: "2-digit",
                                                    minute: "2-digit"
                                                })}
                                            </small>
                                        </div>
                                    );
                                })}
                            </div>
                        </div>
                        {!events.length && <p className="muted">Šią dieną rezervacijų nėra.</p>}
                    </>
                )}
            </section>
            <form className="reservation-form" onSubmit={reserve}>
                <h4>Rezervuoti vietą</h4>
                <label>
                    Pradžia
                    <input
                        type="datetime-local"
                        required
                        min={today + "T00:00"}
                        value={start}
                        onChange={(e) => {
                            setStart(e.target.value);
                            if (e.target.value) changeDay(e.target.value.slice(0, 10));
                        }}
                    />
                </label>
                <label>
                    Pabaiga
                    <input
                        type="datetime-local"
                        required
                        value={end}
                        onChange={(e) => setEnd(e.target.value)}
                    />
                </label>
                <small className="muted">
                    Laikas: {Intl.DateTimeFormat().resolvedOptions().timeZone}. Trukmė:{" "}
                    {Number.isFinite(duration) ? Math.round(duration) : 0} min.
                </small>
                {error && (
                    <p role="alert" className="error">
                        {error}
                    </p>
                )}
                <button
                    className="primary full"
                    disabled={busy || !spot.isReservable || duration <= 0 || duration > maxMinutes}
                >
                    {busy ? "Rezervuojama…" : "Patvirtinti rezervaciją →"}
                </button>
                {duration > maxMinutes && <small className="error">Viršijama {maxMinutes} min. riba.</small>}
            </form>
        </>
    );
}
