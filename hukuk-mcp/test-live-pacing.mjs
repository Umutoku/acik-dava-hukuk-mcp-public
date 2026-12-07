import { setTimeout as delay } from "node:timers/promises";

const minimumSpacingMs = 4100;

export function livePacer() {
    const completed = new Map();

    return {
        async before(targets) {
            const next = Math.max(0, ...targets.map(target => (completed.get(target) ?? 0) + minimumSpacingMs));
            const wait = next - Date.now();
            if (wait > 0) await delay(wait);
        },
        after(targets) {
            const now = Date.now();
            for (const target of targets) completed.set(target, now);
        }
    };
}
