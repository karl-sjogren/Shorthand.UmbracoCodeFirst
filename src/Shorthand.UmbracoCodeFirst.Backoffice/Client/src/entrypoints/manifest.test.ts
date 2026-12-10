import { describe, expect, it, vi } from "vitest";

vi.mock("@umbraco-cms/backoffice/help", () => ({ UMB_HELP_MENU_ALIAS: "Umb.Menu.Help" }));
vi.mock("@umbraco-cms/backoffice/workspace", () => ({
  UMB_WORKSPACE_CONDITION_ALIAS: "Umb.Condition.WorkspaceAlias",
}));
vi.mock("@umbraco-cms/backoffice/content", () => ({ UMB_CONTENT_SECTION_ALIAS: "Umb.Section.Content" }));
vi.mock("@umbraco-cms/backoffice/section", () => ({
  UMB_SECTION_ALIAS_CONDITION_ALIAS: "Umb.Condition.SectionAlias",
  UMB_SECTION_USER_PERMISSION_CONDITION_ALIAS: "Umb.Condition.SectionUserPermission",
}));
vi.mock("@umbraco-cms/backoffice/settings", () => ({ UMB_SETTINGS_SECTION_ALIAS: "Umb.Section.Settings" }));

import { manifests } from "./manifest.js";

describe("documentation help menu item", () => {
  it("links to the documentation site with the Code First icon", () => {
    // Arrange
    const documentation = manifests.find(
      (manifest) => manifest.alias === "Shorthand.UmbracoCodeFirst.MenuItem.Documentation",
    );

    // Act & Assert
    expect(documentation).toMatchObject({
      type: "menuItem",
      kind: "link",
      meta: {
        menus: ["Umb.Menu.Help"],
        label: "#codeFirst_documentation",
        icon: "shorthand-code-first",
        href: "https://karl-sjogren.github.io/Shorthand.UmbracoCodeFirst/",
      },
    });

  });
});

describe("Swedish localization", () => {
  it("registers the Swedish culture and loads its translations", async () => {
    // Arrange
    const manifest = manifests.find(
      (item) => item.alias === "Shorthand.UmbracoCodeFirst.Localization.Sv",
    );

    // Act & Assert
    expect(manifest).toMatchObject({ type: "localization", meta: { culture: "sv" } });
    if (!manifest || !("js" in manifest) || typeof manifest.js !== "function") {
      throw new Error("Swedish localization loader is unavailable");
    }
    const load = manifest.js as () => Promise<typeof import("../localization/sv.js")>;
    const localization = await load();
    expect(localization.default.codeFirst.menuLabel).toBe("Code First");
    expect(localization.default.codeFirst.dataTypesHeadline).toBe("Datatyper");
  });
});

describe("Code First dashboard", () => {
  it("is shown on the Content section to users with access to Settings, after the built-in dashboards", () => {
    // Arrange
    const dashboard = manifests.find(
      (manifest) => manifest.alias === "Shorthand.UmbracoCodeFirst.Dashboard",
    );

    // Act & Assert
    expect(dashboard).toMatchObject({
      type: "dashboard",
      weight: 0,
      meta: {
        label: "#codeFirst_dashboardLabel",
        pathname: "code-first",
      },
      conditions: [
        { alias: "Umb.Condition.SectionAlias", match: "Umb.Section.Content" },
        { alias: "Umb.Condition.SectionUserPermission", match: "Umb.Section.Settings" },
      ],
    });
    expect(dashboard).toHaveProperty("element");
  });

  it("has a section context that badges its tab, registered under the same conditions", () => {
    // Arrange
    const dashboard = manifests.find(
      (manifest) => manifest.alias === "Shorthand.UmbracoCodeFirst.Dashboard",
    );
    const hint = manifests.find(
      (manifest) => manifest.alias === "Shorthand.UmbracoCodeFirst.SectionContext.DashboardHint",
    );

    // Act & Assert
    expect(hint).toMatchObject({ type: "sectionContext", meta: {} });
    expect(hint).toHaveProperty("api");
    expect((hint as { conditions?: unknown }).conditions)
      .toEqual((dashboard as { conditions?: unknown }).conditions);
  });
});
