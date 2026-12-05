import { useState } from "react";
import { api } from "../api";
export default function Auth({ onLogin }) {
    const [role, setRole] = useState(location.pathname.includes("manager") ? "manager" : "driver");
    const [register, setRegister] = useState(false);
    const [message, setMessage] = useState("");
    const [busy, setBusy] = useState(false);
    async function submit(event) {
        event.preventDefault();
        setBusy(true);
        setMessage("");
        const data = Object.fromEntries(new FormData(event.currentTarget));
        try {
            if (register) {
                await api("/auth/register" + (role === "manager" ? "/manager" : ""), "POST", data);
                setRegister(false);
                setMessage("Paskyra sukurta. Prisijunkite.");
            } else {
                await api("/auth/login/" + role, "POST", data);
                await onLogin();
            }
        } catch (error) {
            setMessage(error.message);
        } finally {
            setBusy(false);
        }
    }
    return (
        <main className="auth-layout">
            <section className="auth-intro">
                <span className="eyebrow">MAŽIAU PAIEŠKŲ. DAUGIAU LAIKO.</span>
                <h1>
                    Tavo vieta.
                    <br />
                    <em>Jau laukia.</em>
                </h1>
                <p>Pamatyk aikštelę iš viršaus, pasirink vietą ir suplanuok atvykimą.</p>
                <div className="parking-illustration" aria-hidden="true">
                    {Array.from({ length: 8 }, (_, i) => (
                        <div key={i} className={i === 5 ? "chosen" : ""}>
                            {"A0" + String(i + 1).padStart(2, "0")}
                        </div>
                    ))}
                </div>
                <span className="caption">01 / PASIRINK · 02 / REZERVUOK · 03 / ATVYK</span>
            </section>
            <section className="auth-card">
                <div className="segmented">
                    <button
                        className={role === "driver" ? "active" : ""}
                        onClick={() => {
                            setRole("driver");
                            setMessage("");
                        }}
                    >
                        Vairuotojui
                    </button>
                    <button
                        className={role === "manager" ? "active" : ""}
                        onClick={() => {
                            setRole("manager");
                            setMessage("");
                        }}
                    >
                        Administratoriui
                    </button>
                </div>
                <h2>{register ? "Sukurk paskyrą" : "Sveiki sugrįžę"}</h2>
                <p className="muted">
                    {role === "manager"
                        ? "Tvarkyk savo organizacijos aikšteles."
                        : "Viena paskyra – visoms aikštelėms."}
                </p>
                <form onSubmit={submit} key={role + register}>
                    {register && (
                        <>
                            {role === "manager" && (
                                <label>
                                    Organizacija
                                    <input name="organizationName" required maxLength="120" />
                                </label>
                            )}
                            <div className="form-row">
                                <label>
                                    Vardas
                                    <input
                                        name="firstName"
                                        required
                                        maxLength="80"
                                        autoComplete="given-name"
                                    />
                                </label>
                                <label>
                                    Pavardė
                                    <input
                                        name="lastName"
                                        required
                                        maxLength="80"
                                        autoComplete="family-name"
                                    />
                                </label>
                            </div>
                        </>
                    )}
                    <label>
                        El. paštas
                        <input name="email" type="email" required maxLength="254" autoComplete="username" />
                    </label>
                    <label>
                        Slaptažodis
                        <input
                            name="password"
                            type="password"
                            required
                            minLength={register ? 12 : undefined}
                            maxLength="128"
                            autoComplete={register ? "new-password" : "current-password"}
                        />
                    </label>
                    {register && <small className="muted">Bent 12 simbolių.</small>}
                    {message && (
                        <p role="status" className="notice">
                            {message}
                        </p>
                    )}
                    <button className="primary full" disabled={busy}>
                        {busy ? "Palaukite…" : register ? "Sukurti paskyrą" : "Prisijungti →"}
                    </button>
                </form>
                <button
                    className="text-button full"
                    onClick={() => {
                        setRegister(!register);
                        setMessage("");
                    }}
                >
                    {register ? "Jau turi paskyrą? Prisijunk" : "Neturi paskyros? Registruokis"}
                </button>
            </section>
        </main>
    );
}
