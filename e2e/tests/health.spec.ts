import { expect, test } from "@playwright/test";

test("dashboard displays backend online status", async ({ page }) => {
  await page.goto("/");
  await expect(page.getByTestId("backend-status")).toHaveText("Backend status: online");
});
