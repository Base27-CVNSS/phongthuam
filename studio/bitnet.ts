// Node 24, optional authoring tool. No server, no shell interpolation.
import { spawnSync } from "node:child_process";
import { readFileSync, writeFileSync } from "node:fs";
import { join, resolve } from "node:path";
import assert from "node:assert/strict";

function lines(raw: string): string {
  const turns = raw.normalize("NFC").split(/\r?\n/).map(s=>s.trim())
    .filter(s=>/^@[1-4] +\S/.test(s));
  if (!turns.length) throw Error("Không tìm thấy lời thoại. Kiểm tra mô hình và đầu ra BitNet.");
  return turns.join("\r\n");
}
const [dir, model, file, dest] = process.argv.slice(2);
if (dir === "--test") {
  assert.equal(lines("log\n@1 Chào\n@5 Sai\n@2 Vâng"), "@1 Chào\r\n@2 Vâng");
  assert.throws(()=>lines("..."));
} else {
  if (!dest) throw Error("Cần thư mục BitNet, GGUF, TXT đầu vào và TXT đích.");
  const text = readFileSync(file,"utf8").trim();
  if (!text || text.length>1500) throw Error("Chọn đoạn từ 1 đến 1500 ký tự.");
  const prompt = "Viết hội thoại tiếng Việt. Mỗi dòng bắt đầu bằng @1 hoặc @2 rồi một dấu cách. Nội dung: "+text.replace(/\s+/g," ");
  const result=spawnSync(process.env.BITNET_PYTHON || "python",
    [join(resolve(dir),"run_inference.py"),"-m",resolve(model),"-p",prompt,"-n","512","-t","4","-c","4096"],
    {cwd:resolve(dir), encoding:"utf8",timeout:300000,env:{...process.env,PYTHONUTF8:"1"}});
  if(result.error) throw result.error;
  if(result.status!==0) throw Error(result.stderr);
  writeFileSync(dest,lines(result.stdout),{flag:"wx"});
}
