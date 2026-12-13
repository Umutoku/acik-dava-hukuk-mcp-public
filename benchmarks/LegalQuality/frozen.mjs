import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import { readFileSync } from "node:fs";
import { dataset } from "./dataset.mjs";

export const digest = input => createHash("sha256").update(JSON.stringify(input)).digest("hex");
export const original = dataset();
export const reserved = JSON.parse(readFileSync(new URL("./holdout.json",import.meta.url),"utf8"));
assert.equal(digest(original),"6c65f004563e0236dfe8e8100e9d1a24d83b6bfa55e922ebd05f483c708dac3e");
assert.equal(digest(reserved),"81a360f92ec07ff32fb4a043c449efc85fe2fde0896f59c9eff3ee0fa57929b5");
assert.equal(new Set([...original.all.map(q=>q.question),...reserved.map(q=>q[1])]).size,136);
assert.equal(new Set(reserved.map(q=>q[0])).size,36);

export async function preview(call, {id,question}) {
    const {data,error,ms} = await call("public_source_list",{query:question});
    assert.equal(error,null,id);
    assert.equal(data.networkRequested,false);
    const searches = data.arguments?.searches ?? [];
    const pending = data.candidates.filter(c=>!c.nextArguments).map(c=>({source:c.source,mode:c.mode}));
    return {id,question,searches,pending,ms};
}
