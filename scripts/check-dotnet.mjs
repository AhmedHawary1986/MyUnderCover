import { execSync } from "node:child_process";
import { existsSync, readdirSync, readFileSync, rmSync } from "node:fs";
import { join } from "node:path";

const threshold = Number(process.env.DOTNET_COVERAGE_THRESHOLD ?? "80");

function run(command) {
  execSync(command, { stdio: "inherit" });
}

for (const testDir of ["backend.Tests", "agent.Tests"]) {
  const resultsDir = join(process.cwd(), testDir, "TestResults");
  if (existsSync(resultsDir)) {
    rmSync(resultsDir, { recursive: true, force: true });
  }
}

run("dotnet format --verify-no-changes");
run("dotnet build --no-restore -warnaserror");
run('dotnet test --no-build --collect:"XPlat Code Coverage"');

function findCoverageFiles(dir) {
  if (!existsSync(dir)) return [];
  const files = [];
  for (const entry of readdirSync(dir, { withFileTypes: true })) {
    const fullPath = join(dir, entry.name);
    if (entry.isDirectory()) {
      files.push(...findCoverageFiles(fullPath));
    } else if (entry.name === "coverage.cobertura.xml") {
      files.push(fullPath);
    }
  }
  return files;
}

let failed = false;
for (const testDir of ["backend.Tests", "agent.Tests"]) {
  const files = findCoverageFiles(join(process.cwd(), testDir, "TestResults"));
  if (files.length === 0) {
    console.error(`No coverage report found for ${testDir}`);
    failed = true;
    continue;
  }
  const xml = readFileSync(files[0], "utf8");
  const match = xml.match(/line-rate="([0-9.]+)"/);
  if (!match) {
    console.error(`Could not parse line-rate in ${files[0]}`);
    failed = true;
    continue;
  }
  const percent = Number(match[1]) * 100;
  console.log(`${testDir}: line coverage ${percent.toFixed(1)}% (minimum ${threshold}%)`);
  if (percent < threshold) {
    console.error(`${testDir}: coverage ${percent.toFixed(1)}% is below ${threshold}%`);
    failed = true;
  }
}

if (failed) {
  process.exit(1);
}
