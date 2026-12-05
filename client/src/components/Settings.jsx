import { useEffect, useState } from "react";
import Modal from "./Modal";
import { api } from "../api";
export default function Settings({ onClose, onSaved }) {
    const [minutes, setMinutes] = useState(""),
        [error, setError] = useState(""),
        [busy, setBusy] = useState(false);
    useEffect(() => {
        api("/manager/settings")
            .then((s) => setMinutes(s.maxReservationMinutes))
            .catch((e) => setError(e.message));
    }, []);
    async function save(e) {
        e.preventDefault();
        setBusy(true);
        try {
            await api("/manager/settings", "PUT", { maxReservationMinutes: Number(minutes) });
            onSaved();
            onClose();
        } catch (e) {
            setError(e.message);
        } finally {
            setBusy(false);
        }
    }
    return (
        <Modal title="Organizacijos nustatymai" onClose={onClose}>
            <form className="modal-body" onSubmit={save}>
                <label>
                    Maksimali rezervacijos trukmė (min.)
                    <input
                        type="number"
                        min="1"
                        max="10080"
                        step="1"
                        required
                        value={minutes}
                        onChange={(e) => setMinutes(e.target.value)}
                    />
                </label>
                <p className="muted">
                    Taikoma aikštelėms be atskiros ribos. 60 min. = 1 val. Esamos rezervacijos nesikeičia.
                </p>
                {error && (
                    <p className="error" role="alert">
                        {error}
                    </p>
                )}
                <button className="primary" disabled={busy || minutes === ""}>
                    Išsaugoti
                </button>
            </form>
        </Modal>
    );
}
