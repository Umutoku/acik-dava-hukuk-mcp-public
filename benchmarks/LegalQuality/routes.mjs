import { writeFileSync } from "node:fs";
import { dataset } from "./dataset.mjs";
import { session } from "./stdio.mjs";

const [, , exe, state, file] = process.argv;
const { all } = dataset();
await session(exe, state, [], async (call, info) => {
    const results = [];
    for (const { id, question } of all) {
        const { data, error, ms } = await call("public_source_list", { query: question });
        if (data.networkRequested === true) throw Error("Plan için ağ çağrısı yapıldı");
        results.push({ id, error, ms, status: data.status, sources: data.candidates?.map(c => c.source) ?? [],
            planned: data.arguments?.searches?.map(s => s.source) ?? [] });
    }
    writeFileSync(file, results.map(r => JSON.stringify(r)).join("\n") + "\n", { flag: "wx" });
    console.log(info, results.length, results.filter(r => r.error).length);
});
