import { test } from "@playwright/test";
test("shots", async ({ page }) => {
  await page.setViewportSize({ width: 1200, height: 800 });
  await page.goto("/");
  await page.getByText("$0.0015").waitFor();
  await page.screenshot({ path: "C:/Users/Ahmed.Elhawary/AppData/Local/Temp/claude/s/589090044445/scratchpad/queue.png" });
  await page.goto("/claims/CLM-1001");
  await page.getByText("Provider: OpenAI").waitFor();
  await page.screenshot({ path: "C:/Users/Ahmed.Elhawary/AppData/Local/Temp/claude/s/589090044445/scratchpad/claim.png", fullPage: true });
});
