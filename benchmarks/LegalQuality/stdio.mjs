import { spawn } from "node:child_process";
import { once } from "node:events";
import { resolve } from "node:path";
import { createInterface } from "node:readline";

export async function session(exe, state, approvals, run) {
    const child = spawn(resolve(exe), ["--state-directory", resolve(state), ...approvals],
        { stdio: ["pipe", "pipe", "inherit"] });
    const lines = createInterface({ input: child.stdout })[Symbol.asyncIterator]();
    const exit = once(child, "exit");
    let id = 0;
    const send = msg => child.stdin.write(JSON.stringify({ jsonrpc: "2.0", ...msg }) + "\n");

    async function request(method, params) {
        const timer = setTimeout(() => child.kill(), 90_000);
        try {
            send({ id: ++id, method, params });
            for (;;) {
                const line = await lines.next();
                if (line.done) throw Error("MCP kapandı veya süre aşıldı");
                const reply = JSON.parse(line.value);
                if (reply.id === undefined) continue;
                if (reply.id !== id || reply.error) throw Error("MCP protokol hatası " + method);
                return reply.result;
            }
        } finally {
            clearTimeout(timer);
        }
    }

    try {
        const init = await request("initialize", { protocolVersion: "2025-11-25", capabilities: {},
            clientInfo: { name: "hukuk-quality", version: "1" } });
        send({ method: "notifications/initialized" });
        const result = await run(async (name, args) => {
            const start = performance.now();
            const response = await request("tools/call", { name, arguments: args });
            const data = response.structuredContent ?? JSON.parse(response.content[0].text);
            return { data, error: response.isError ? data.code ?? "tool-error" : null,
                ms: Math.round(performance.now() - start) };
        }, init.serverInfo);
        child.stdin.end();
        if ((await exit)[0] !== 0) throw Error("MCP çıkış kodu");
        return result;
    } finally {
        if (child.exitCode === null && !child.signalCode) child.kill();
    }
}
