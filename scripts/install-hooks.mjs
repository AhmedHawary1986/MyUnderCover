import { chmodSync, existsSync, mkdirSync, writeFileSync } from "node:fs";
import { join } from "node:path";

const gitDir = join(process.cwd(), ".git");
if (!existsSync(gitDir)) {
  process.exit(0);
}

const hooksDir = join(gitDir, "hooks");
mkdirSync(hooksDir, { recursive: true });

const hookPath = join(hooksDir, "pre-commit");
const hookScript = `#!/bin/sh
set -e
npm run check:dotnet
npm run check:dashboard
`;

writeFileSync(hookPath, hookScript, "utf8");
chmodSync(hookPath, 0o755);
