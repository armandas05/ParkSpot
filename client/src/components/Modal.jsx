import { useEffect, useRef } from "react";
export default function Modal({ title, onClose, children, wide = false }) {
    const ref = useRef(null);
    useEffect(() => {
        const dialog = ref.current;
        dialog.showModal();
        document.body.style.overflow = "hidden";
        return () => {
            document.body.style.overflow = "";
            dialog.close();
        };
    }, []);
    return (
        <dialog
            ref={ref}
            className={wide ? "modal wide" : "modal"}
            onCancel={(event) => {
                event.preventDefault();
                onClose();
            }}
            aria-label={title}
        >
            <header className="modal-header">
                <div>
                    <span className="eyebrow">PARKSPOT / {wide ? "AIKŠTELĖS PLANAS" : "NUSTATYMAI"}</span>
                    <h2>{title}</h2>
                </div>
                <button type="button" className="icon-button" onClick={onClose} aria-label="Uždaryti langą">
                    ✕
                </button>
            </header>
            {children}
        </dialog>
    );
}
