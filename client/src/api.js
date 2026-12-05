export async function api(path, method = "GET", body, signal) {
    const response = await fetch("/api" + path, {
        method,
        credentials: "same-origin",
        signal,
        headers: { "Content-Type": "application/json" },
        body: body === undefined ? undefined : JSON.stringify(body)
    });
    if (!response.ok) {
        const result = await response.json().catch(() => ({}));
        throw new Error(
            result.message ||
                { 401: "Prisijunkite iš naujo.", 403: "Šis veiksmas jums neleidžiamas." }[response.status] ||
                "Užklausa nepavyko."
        );
    }
    return response.status === 204 ? null : response.json();
}
export function utc(value) {
    return new Date(/Z$|[+-]\d{2}:\d{2}$/.test(value) ? value : value + "Z");
}
export function dateInput(date) {
    return new Date(date.getTime() - date.getTimezoneOffset() * 60000).toISOString().slice(0, 10);
}
export function dateTimeInput(date) {
    return new Date(date.getTime() - date.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
}
export function formatDate(value) {
    return utc(value).toLocaleString("lt-LT", { dateStyle: "short", timeStyle: "short" });
}
export function nextStart() {
    return new Date(Math.ceil((Date.now() + 60000) / 300000) * 300000);
}
