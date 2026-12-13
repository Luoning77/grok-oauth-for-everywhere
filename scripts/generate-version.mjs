import { execFileSync } from "node:child_process";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");

function git(args) {
  return execFileSync("git", args, { cwd: repoRoot, encoding: "utf8" }).trim();
}

const hash = git(["rev-parse", "--short=7", "HEAD"]);
const now = new Date();
const year = String(now.getFullYear()).slice(2);
const month = String(now.getMonth() + 1).padStart(2, "0");

let monthlyCommits = 0;
try {
  const since = `${now.getFullYear()}-${month}-01T00:00:00`;
  monthlyCommits = Number.parseInt(git(["rev-list", "--count", "--since", since, "HEAD"]), 10) || 0;
} catch {
  monthlyCommits = 0;
}
if (monthlyCommits < 1) {
  monthlyCommits = 1;
}

const buildVersion = `${year}.${month}.${hash}`;
const packageVersion = `${year}.${month}.${monthlyCommits}+${hash}`;

fs.writeFileSync(path.join(repoRoot, "VERSION"), `${buildVersion}\n`, "utf8");
fs.writeFileSync(path.join(repoRoot, "VERSION.semver"), `${packageVersion}\n`, "utf8");

console.log(`VERSION=${buildVersion}`);
console.log(`PACKAGE_VERSION=${packageVersion}`);
