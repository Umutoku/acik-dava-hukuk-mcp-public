import assert from "node:assert/strict";
import { existsSync, mkdtempSync, readdirSync } from "node:fs";
import { join } from "node:path";
import { session } from "./stdio.mjs";

const [, , exe, root] = process.argv;
const state=mkdtempSync(join(root,"private-fixture-"));
const cases=["sentetik@example.invalid","11111111111","0500 111 22 33"];
await session(exe,state,[],async call=>{
    for (const marker of cases) {
        const query="Yargıtay emsal karar "+marker;
        const result=await call("public_source_list",{query});
        assert.equal(result.error,"invalid-parameters");
        assert.ok(!JSON.stringify(result.data).includes(marker));
        const args={source:"yargitay",query};
        for (const [tool,input] of [["public_search",args],["public_search_batch",{searches:[args]}]]) {
            const denied=await call(tool,input);
            assert.ok(["invalid-query","invalid-parameters"].includes(denied.error),tool+" "+denied.error);
            assert.ok(!JSON.stringify(denied.data).includes(marker));
        }
    }
    const denied=await call("public_search",{source:"yargitay",query:"örnek kira kararı"});
    assert.equal(denied.error,"needs-review");
    const recovery=await call("public_source_list",{query:"HMK 119"});
    assert.equal(recovery.error,null);
    assert.equal(recovery.data.networkRequested,false);
});
const journal=join(state,"network-journal");
assert.ok(!existsSync(journal)||!readdirSync(journal).length);
assert.ok(!readdirSync(state).some(name=>name.endsWith(".state")));
console.log("Synthetic markers rejected on plan, search and batch. No echo, no requests, session recovered.");
