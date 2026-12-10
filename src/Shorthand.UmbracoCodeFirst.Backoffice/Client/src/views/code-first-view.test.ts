import { describe, expect, it, vi } from "vitest";
import type { StatusItem } from "../types/code-first.types";

vi.mock("@umbraco-cms/backoffice/lit-element", () => ({
  UmbLitElement: class {
    localize = { term: (key: string) => key, lang: () => "en" };
  },
}));

vi.mock("@umbraco-cms/backoffice/external/lit", () => {
  const template = (parts: TemplateStringsArray, ...values: unknown[]) =>
    parts.reduce(
      (result, part, index) =>
        result + part + (Array.isArray(values[index])
          ? values[index].join("")
          : String(values[index] ?? "")),
      "",
    );
  return {
    html: template,
    css: template,
    customElement: () => (target: unknown) => target,
    state: () => () => {},
  };
});

vi.mock("../api/client.gen.js", () => ({ client: {} }));

vi.mock("@umbraco-cms/backoffice/modal", () => ({
  UmbModalToken: class {},
  umbOpenModal: vi.fn().mockResolvedValue(undefined),
}));

vi.mock("../api/sdk.gen.js", async (importOriginal) => ({
  ...(await importOriginal<typeof import("../api/sdk.gen.js")>()),
  getShorthandumbracocodefirstbackofficeCleanupPreview: vi.fn(),
  postShorthandumbracocodefirstbackofficeCleanup: vi.fn(),
}));

import {
  getShorthandumbracocodefirstbackofficeCleanupPreview,
  postShorthandumbracocodefirstbackofficeCleanup,
} from "../api/sdk.gen.js";
import CodeFirstView from "./code-first-view";

function renderStatus(status: string, message?: string): string {
  const view = new CodeFirstView() as unknown as {
    renderDefinitionTable: (headline: string, definitions: StatusItem[], showProperties: boolean) => string;
  };
  const definition = {
    alias: "article",
    kind: "DocumentType",
    name: "Article",
    folder: "/",
    status,
    message,
    propertyCount: 0,
  } as StatusItem;
  return view.renderDefinitionTable("Documents", [definition], true);
}

describe("code-first status messages", () => {
  it("formats synchronization dates using the backoffice language", () => {
    // Arrange
    const view = new CodeFirstView() as unknown as {
      localize: { lang: () => string };
      formatCompletedAt: (value: string) => string;
    };
    view.localize.lang = () => "sv-SE";
    const timestamp = "2026-11-11T00:00:00Z";

    // Act
    const formatted = view.formatCompletedAt(timestamp);

    // Assert
    expect(formatted).toBe(new Intl.DateTimeFormat("sv-SE", {
      dateStyle: "medium",
      timeStyle: "short",
    }).format(new Date(timestamp)));
  });

  it.each([
    ["Created", "codeFirst_statusCreated"],
    ["updated", "codeFirst_statusUpdated"],
    ["Unchanged", "codeFirst_statusUnchanged"],
    ["Skipped", "codeFirst_statusSkipped"],
    ["Failed", "codeFirst_statusFailed"],
    ["Pending", "codeFirst_statusPending"],
    ["CustomStatus", "CustomStatus"],
    ["constructor", "constructor"],
  ])("localizes the %s status and preserves unknown values", (status, expected) => {
    // Act
    const table = renderStatus(status);

    // Assert
    expect(table).toContain(expected);
  });

  it.each([
    ["1.2.3", "1.2.3"],
    [undefined, "codeFirst_versionUnknown"],
  ])("shows the library version by the title, separate from synchronization", (version, expected) => {
    // Arrange
    const view = new CodeFirstView() as unknown as {
      status: unknown;
      render: () => string;
    };
    view.status = {
      version,
      hasReport: false,
      failedCount: 0,
      dataTypes: [],
      documentTypes: [],
      elementTypes: [],
      mediaTypes: [],
      memberTypes: [],
      templates: [],
    };

    // Act
    const output = view.render();
    const title = output.split('<div class="header-title">')[1].split("</div>")[0];
    const synchronization = output.split('<div class="header-meta">')[1].split("</div>")[0];

    // Assert
    expect(title).toContain("codeFirst_version");
    expect(title).toContain(expected);
    expect(synchronization).not.toContain("codeFirst_version");
  });

  it("places available navigation and source actions in the row popover", () => {
    // Arrange
    const view = new CodeFirstView() as unknown as {
      renderDefinitionTable: (headline: string, definitions: StatusItem[], showProperties: boolean) => string;
    };
    const definition = {
      alias: "article",
      kind: "DocumentType",
      name: "Article",
      folder: "/",
      status: "Unchanged",
      backofficeUrl: "/umbraco/section/settings/workspace/document-type/edit/123",
      generatedSourceId: "source-id",
    } as StatusItem;

    // Act
    const output = view.renderDefinitionTable("Documents", [definition], true);
    const noActions = view.renderDefinitionTable("Documents", [{
      ...definition, backofficeUrl: undefined, generatedSourceId: undefined,
    }], true);

    // Assert
    expect(output).toContain("<td>Article</td>");
    expect(output).toContain("<uui-popover-container");
    expect(output).toContain(`href=${definition.backofficeUrl}`);
    expect(output).toContain("codeFirst_openInUmbraco");
    expect(output).toContain("codeFirst_viewGeneratedSource");
    expect(noActions).not.toContain("<uui-popover-container");
  });

  it("only offers generated code when the definition has a source ID", () => {
    // Arrange
    const view = new CodeFirstView() as unknown as {
      renderDefinitionTable: (headline: string, definitions: StatusItem[], showProperties: boolean, isTemplate: boolean) => string;
    };
    const template = {
      alias: "landingPage",
      kind: "Template",
      name: "Landing Page",
      folder: "/",
      status: "Unchanged",
    } as StatusItem;

    // Act
    const unavailable = view.renderDefinitionTable("Templates", [template], false, true);
    const available = view.renderDefinitionTable("Templates", [{ ...template, generatedSourceId: "source-id" }], false, true);

    // Assert
    expect(unavailable).not.toContain("codeFirst_viewGeneratedSource");
    expect(available).toContain("codeFirst_viewGeneratedSource");
  });

  it("renders template aliases and synchronization outcomes", () => {
    // Arrange
    const view = new CodeFirstView() as unknown as {
      renderDefinitionTable: (headline: string, definitions: StatusItem[], showProperties: boolean, isTemplate: boolean) => string;
    };
    const template = {
      alias: "landingPage",
      kind: "Template",
      name: "Landing Page",
      folder: "/",
      status: "Skipped",
      message: "Not owned.",
    } as StatusItem;

    // Act
    const output = view.renderDefinitionTable("Templates", [template], false, true);

    // Assert
    expect(output).toContain("landingPage");
    expect(output).toContain("Not owned.");
    expect(output).not.toContain("codeFirst_editor");
    expect(output).not.toContain("codeFirst_properties");
  });

  it("shows a pending header without a completion time when no report exists", () => {
    // Arrange
    const view = new CodeFirstView() as unknown as {
      status: unknown;
      render: () => string;
    };
    view.status = {
      hasReport: false,
      completedAt: "0001-01-01T00:00:00+00:00",
      failedCount: 0,
      dataTypes: [],
      documentTypes: [],
      elementTypes: [],
      mediaTypes: [],
      memberTypes: [],
      templates: [],
    };

    // Act
    const output = view.render();

    // Assert
    expect(output).toContain("codeFirst_synchronizationPending");
    expect(output).toContain("sync-status-pending");
    expect(output).not.toContain("codeFirst_synchronizationComplete");
    expect(output).not.toContain("codeFirst_lastSynchronized");
  });

  it("shows an orchestration failure even when no definitions exist", () => {
    // Arrange
    const view = new CodeFirstView() as unknown as {
      status: unknown;
      render: () => string;
    };
    view.status = {
      hasReport: true,
      completedAt: "2026-11-11T00:00:00Z",
      synchronizationError: "Coordination unavailable.",
      failedCount: 0,
      dataTypes: [],
      documentTypes: [],
      elementTypes: [],
      mediaTypes: [],
      memberTypes: [],
      templates: [],
    };

    // Act
    const output = view.render();

    // Assert
    expect(output).toContain("codeFirst_synchronizationFailed");
    expect(output).toContain("Coordination unavailable.");
    expect(output).toContain("sync-status-error");
  });

  it("renders a skipped reason without a failure indicator", () => {
    // Arrange
    const reason = "Not owned by code-first.";

    // Act
    const table = renderStatus("Skipped", reason);

    // Assert
    expect(table).toContain(reason);
    expect(table).toContain('class=status-message');
    expect(table).not.toContain("failure-indicator");
    expect(table).not.toContain("failed-row");
  });

  it("retains failure styling and its message", () => {
    // Arrange
    const message = "Synchronization failed.";

    // Act
    const table = renderStatus("Failed", message);

    // Assert
    expect(table).toContain(message);
    expect(table).toContain("status-message status-error");
    expect(table).toContain("failure-indicator");
    expect(table).toContain("failed-row");
  });

  it("does not render a message when none is provided", () => {
    // Arrange
    const status = "Unchanged";

    // Act
    const table = renderStatus(status);

    // Assert
    expect(table).not.toContain("status-message");
  });
});

describe("expanded definition details", () => {
  it("localizes known cleanup kinds and preserves unknown kinds", () => {
    // Arrange
    const view = new CodeFirstView() as unknown as {
      cleanup: unknown;
      renderCleanup: () => string;
    };
    view.cleanup = {
      items: [
        { key: "DocumentType:::article", kind: "DocumentType", name: "Article", alias: "article" },
        { key: "CustomKind:::other", kind: "CustomKind", name: "Other", alias: "other" },
      ],
    };

    // Act
    const cleanup = view.renderCleanup();

    // Assert
    expect(cleanup).toContain("codeFirst_kindDocumentType");
    expect(cleanup).toContain("CustomKind");
  });

  it("localizes affirmative settings", () => {
    // Arrange
    const view = new CodeFirstView() as unknown as {
      renderDefinitionSettings: (definition: StatusItem) => string;
    };
    const definition = {
      allowAsRoot: true,
      allowInLibrary: true,
      allowedTemplateAliases: [],
      allowedChildAliases: [],
      compositionAliases: [],
      groups: [],
      tabs: [],
    } as unknown as StatusItem;

    // Act
    const settings = view.renderDefinitionSettings(definition);

    // Assert
    expect(settings.match(/codeFirst_yes/g)).toHaveLength(2);
  });

  it("spans every column of an expanded content type", () => {
    // Arrange
    const view = new CodeFirstView() as unknown as {
      expandedAlias: string;
      renderDefinitionTable: (headline: string, definitions: StatusItem[], showProperties: boolean) => string;
    };
    view.expandedAlias = "article";
    const definition = {
      alias: "article",
      kind: "DocumentType",
      name: "Article",
      folder: "/",
      status: "Updated",
      propertyCount: 0,
      properties: [],
      allowedTemplateAliases: [],
      allowedChildAliases: [],
      compositionAliases: [],
      groups: [],
      tabs: [],
    } as unknown as StatusItem;

    // Act
    const table = view.renderDefinitionTable("Definitions", [definition], true);

    // Assert
    expect(table).toContain("<td colspan=6>");
    expect(table).toContain("tabindex=0");
    expect(table).not.toContain("<uui-table-cell colspan=");
  });

  it("does not expand or keyboard-focus data type rows, even if an alias matches an expanded type", () => {
    // Arrange
    const view = new CodeFirstView() as unknown as {
      expandedAlias: string;
      renderDefinitionTable: (headline: string, definitions: StatusItem[], showProperties: boolean) => string;
    };
    view.expandedAlias = "shared";
    const definition = {
      alias: "shared",
      kind: "DataType",
      name: "Shared",
      folder: "/",
      status: "Unchanged",
      backofficeUrl: "/umbraco/section/settings/workspace/data-type/edit/123",
      generatedSourceId: "source-id",
    } as StatusItem;

    // Act
    const table = view.renderDefinitionTable("Data types", [definition], false);

    // Assert
    expect(table).toContain("tabindex=-1");
    expect(table).not.toContain("expandable-row");
    expect(table).not.toContain("details-row");
    expect(table).toContain("codeFirst_openInUmbraco");
    expect(table).toContain("codeFirst_viewGeneratedSource");
  });

  it.each(["icon-barcode", "my-custom-icon"])(
    "renders the %s icon alongside its alias",
    (icon) => {
      // Arrange
      const view = new CodeFirstView() as unknown as {
        renderDefinitionSettings: (definition: StatusItem) => string;
      };
      const definition = {
        icon,
        allowedTemplateAliases: [],
        allowedChildAliases: [],
        compositionAliases: [],
        groups: [],
        tabs: [],
      } as unknown as StatusItem;

      // Act
      const settings = view.renderDefinitionSettings(definition);

      // Assert
      expect(settings).toContain(`<umb-icon name=${icon} aria-hidden="true">`);
      expect(settings).toMatch(new RegExp(`</umb-icon>\\s+${icon}\\s*</dd>`));
    },
  );

  it("omits the icon when no alias is specified", () => {
    // Arrange
    const view = new CodeFirstView() as unknown as {
      renderDefinitionSettings: (definition: StatusItem) => string;
    };
    const definition = {
      description: "Description",
      allowedTemplateAliases: [],
      allowedChildAliases: [],
      compositionAliases: [],
      groups: [],
      tabs: [],
    } as unknown as StatusItem;

    // Act
    const settings = view.renderDefinitionSettings(definition);

    // Assert
    expect(settings).toContain("Description");
    expect(settings).not.toContain("<umb-icon");
  });

  it("renders a collection summary", () => {
    // Arrange
    const view = new CodeFirstView() as unknown as {
      renderDefinitionSettings: (definition: StatusItem) => string;
    };
    const definition = {
      collection: { list: true, grid: false, pageSize: 25 },
      allowedTemplateAliases: [],
      allowedChildAliases: [],
      compositionAliases: [],
      groups: [],
      tabs: [],
    } as unknown as StatusItem;

    // Act
    const settings = view.renderDefinitionSettings(definition);

    // Assert
    expect(settings).toContain("codeFirst_collection");
    expect(settings).toContain("codeFirst_collectionList");
    expect(settings).not.toContain("codeFirst_collectionGrid");
    expect(settings).toContain("codeFirst_collectionPageSize");
  });

  it.each([
    [
      { preventCleanup: true, keepAllVersionsNewerThanDays: null, keepLatestVersionPerDayForDays: null },
      ["codeFirst_historyCleanupPrevented"],
      ["codeFirst_historyCleanupKeepAll"],
    ],
    [
      { preventCleanup: false, keepAllVersionsNewerThanDays: 7, keepLatestVersionPerDayForDays: null },
      ["codeFirst_historyCleanupKeepAll", "codeFirst_historyCleanupKeepLatest"],
      ["codeFirst_historyCleanupPrevented"],
    ],
  ])("renders a history cleanup summary", (historyCleanup, expected, unexpected) => {
    // Arrange
    const view = new CodeFirstView() as unknown as {
      renderDefinitionSettings: (definition: StatusItem) => string;
    };
    const definition = {
      historyCleanup,
      allowedTemplateAliases: [],
      allowedChildAliases: [],
      compositionAliases: [],
      groups: [],
      tabs: [],
    } as unknown as StatusItem;

    // Act
    const settings = view.renderDefinitionSettings(definition);

    // Assert
    expect(settings).toContain("codeFirst_historyCleanup");
    expected.forEach((term) => expect(settings).toContain(term));
    unexpected.forEach((term) => expect(settings).not.toContain(term));
  });

  it("renders a property's variations", () => {
    // Arrange
    const view = new CodeFirstView() as unknown as {
      renderProperties: (definition: StatusItem) => string;
    };
    const definition = {
      name: "Blog Post",
      properties: [
        { alias: "mainHeading", name: "Main heading", dataTypeAlias: "textstring", sortOrder: 0, mandatory: false, labelOnTop: false, variations: "Culture" },
        { alias: "author", name: "Author", dataTypeAlias: "textstring", sortOrder: 1, mandatory: false, labelOnTop: false },
      ],
      allowedTemplateAliases: [],
      allowedChildAliases: [],
      compositionAliases: [],
      groups: [],
      tabs: [],
    } as unknown as StatusItem;

    // Act
    const output = view.renderProperties(definition);

    // Assert
    expect(output.match(/codeFirst_variesBy/g)).toHaveLength(1);
  });

  it("renders a member property's sensitive and member access settings", () => {
    // Arrange
    const view = new CodeFirstView() as unknown as {
      renderProperties: (definition: StatusItem) => string;
    };
    const definition = {
      name: "Member Profile",
      properties: [
        { alias: "dateOfBirth", name: "Date of birth", dataTypeAlias: "date", sortOrder: 0, mandatory: false, labelOnTop: false, isSensitive: true },
        { alias: "nickname", name: "Nickname", dataTypeAlias: "textstring", sortOrder: 1, mandatory: false, labelOnTop: false, memberCanEdit: true, memberCanView: true },
        { alias: "notes", name: "Notes", dataTypeAlias: "textstring", sortOrder: 2, mandatory: false, labelOnTop: false },
      ],
      allowedTemplateAliases: [],
      allowedChildAliases: [],
      compositionAliases: [],
      groups: [],
      tabs: [],
    } as unknown as StatusItem;

    // Act
    const output = view.renderProperties(definition);

    // Assert
    expect(output.match(/codeFirst_sensitive/g)).toHaveLength(1);
    expect(output.match(/codeFirst_memberCanEdit/g)).toHaveLength(1);
    expect(output.match(/codeFirst_memberCanView/g)).toHaveLength(1);
  });

  it("renders a mandatory property's message", () => {
    // Arrange
    const view = new CodeFirstView() as unknown as {
      renderProperties: (definition: StatusItem) => string;
    };
    const definition = {
      name: "Page",
      properties: [
        { alias: "heading", name: "Heading", dataTypeAlias: "textstring", sortOrder: 0, mandatory: true, labelOnTop: false, mandatoryMessage: "Enter a heading" },
        { alias: "intro", name: "Intro", dataTypeAlias: "textstring", sortOrder: 1, mandatory: false, labelOnTop: false, mandatoryMessage: "Ignored" },
      ],
      allowedTemplateAliases: [],
      allowedChildAliases: [],
      compositionAliases: [],
      groups: [],
      tabs: [],
    } as unknown as StatusItem;

    // Act
    const output = JSON.stringify(view.renderProperties(definition));

    // Assert
    expect(output).toContain("Enter a heading");
    expect(output).not.toContain("Ignored");
  });
});

describe("languages", () => {
  it("renders language settings, outcomes and the workspace link", () => {
    // Arrange
    const view = new CodeFirstView() as unknown as {
      renderLanguageTable: (headline: string, languages: StatusItem[]) => string;
    };
    const english = {
      alias: "en-US",
      kind: "Language",
      name: "English (United States)",
      folder: "/",
      status: "Unchanged",
      backofficeUrl: "/umbraco/section/settings/workspace/language/edit/en-US",
      language: { isDefault: true, isMandatory: false, fallbackIsoCode: null },
    } as unknown as StatusItem;
    const swedish = {
      alias: "sv-SE",
      kind: "Language",
      name: "Swedish",
      folder: "/",
      status: "Failed",
      message: "Could not create language.",
      language: { isDefault: false, isMandatory: true, fallbackIsoCode: "en-US" },
    } as unknown as StatusItem;

    // Act
    const output = view.renderLanguageTable("Languages", [swedish, english]);

    // Assert
    expect(output).toContain("<td>en-US</td>");
    expect(output).toContain("<td>sv-SE</td>");
    expect(output).toContain("codeFirst_isoCode");
    expect(output).toContain(`href=${english.backofficeUrl}`);
    expect(output).toContain("Could not create language.");
    expect(output).toContain("failed-row");
    expect(output.match(/codeFirst_yes/g)).toHaveLength(2);
  });

  it("only lists languages when the registry declares some", () => {
    // Arrange
    const view = new CodeFirstView() as unknown as {
      status: unknown;
      render: () => string;
    };
    const status = {
      definitionCount: 0, dataTypeCount: 0, documentTypeCount: 0, elementTypeCount: 0, mediaTypeCount: 0,
      memberTypeCount: 0, templateCount: 0, createdCount: 0, updatedCount: 0, unchangedCount: 0,
      skippedCount: 0, failedCount: 0, completedAt: "2026-01-01T00:00:00Z", hasReport: true,
      dataTypes: [], documentTypes: [], elementTypes: [], mediaTypes: [], memberTypes: [], templates: [],
    };

    // Act
    view.status = { ...status, languageCount: 0, languages: [] };
    const without = view.render();
    view.status = {
      ...status,
      languageCount: 1,
      languages: [{ alias: "sv-SE", kind: "Language", name: "Swedish", folder: "/", status: "Created" }],
    };
    const withLanguages = view.render();

    // Assert
    expect(without).not.toContain("codeFirst_languagesHeadline");
    expect(withLanguages).toContain("codeFirst_languagesHeadline");
  });
});

describe("webhooks", () => {
  it("renders webhook events, content types, outcomes and the workspace link", () => {
    // Arrange
    const view = new CodeFirstView() as unknown as {
      renderWebhookTable: (headline: string, webhooks: StatusItem[]) => string;
    };
    const published = {
      alias: "blogPostPublished",
      kind: "Webhook",
      name: "Blog post published",
      folder: "/",
      status: "Created",
      message: "No URL is configured (Shorthand:UmbracoCodeFirst:Webhooks:blogPostPublished:Url), so the webhook is disabled.",
      backofficeUrl: "/umbraco/section/settings/workspace/webhook/edit/6b5c1f0e-3c3e-4f5a-9c1d-2f3e4a5b6c7d",
      webhook: { events: ["Umbraco.ContentPublish", "Umbraco.ContentUnpublish"], contentTypeAliases: ["blogPost"], enabled: true },
    } as unknown as StatusItem;
    const media = {
      alias: "mediaSaved",
      kind: "Webhook",
      name: "Media saved",
      folder: "/",
      status: "Failed",
      message: "Could not create webhook.",
      webhook: { events: ["Umbraco.MediaSave"], contentTypeAliases: [], enabled: false },
    } as unknown as StatusItem;

    // Act
    const output = view.renderWebhookTable("Webhooks", [media, published]);

    // Assert
    expect(output).toContain("Umbraco.ContentPublish, Umbraco.ContentUnpublish");
    expect(output).toContain("<td>blogPost</td>");
    expect(output).toContain("codeFirst_webhookAllContentTypes");
    expect(output).toContain(`href=${published.backofficeUrl}`);
    expect(output).toContain("so the webhook is disabled.");
    expect(output).toContain("failed-row");
    expect(output.match(/codeFirst_yes/g)).toHaveLength(1);
  });

  it("only lists webhooks when the registry declares some", () => {
    // Arrange
    const view = new CodeFirstView() as unknown as {
      status: unknown;
      render: () => string;
    };
    const status = {
      definitionCount: 0, dataTypeCount: 0, documentTypeCount: 0, elementTypeCount: 0, mediaTypeCount: 0,
      memberTypeCount: 0, templateCount: 0, createdCount: 0, updatedCount: 0, unchangedCount: 0,
      skippedCount: 0, failedCount: 0, completedAt: "2026-01-01T00:00:00Z", hasReport: true,
      dataTypes: [], documentTypes: [], elementTypes: [], mediaTypes: [], memberTypes: [], templates: [],
    };

    // Act
    view.status = { ...status, webhookCount: 0, webhooks: [] };
    const without = view.render();
    view.status = {
      ...status,
      webhookCount: 1,
      webhooks: [{ alias: "searchIndex", kind: "Webhook", name: "Search index", folder: "/", status: "Created" }],
    };
    const withWebhooks = view.render();

    // Assert
    expect(without).not.toContain("codeFirst_webhooksHeadline");
    expect(withWebhooks).toContain("codeFirst_webhooksHeadline");
  });
});

describe("definition tabs", () => {
  type TabView = {
    status: unknown;
    activeTab?: string;
    expandedAlias?: string;
    render: () => string;
    selectTab: (id: string) => void;
  };

  const emptyStatus = {
    definitionCount: 0, dataTypeCount: 0, documentTypeCount: 0, elementTypeCount: 0, mediaTypeCount: 0,
    memberTypeCount: 0, templateCount: 0, createdCount: 0, updatedCount: 0, unchangedCount: 0,
    skippedCount: 0, failedCount: 0, completedAt: "2026-01-01T00:00:00Z", hasReport: true,
    dataTypes: [], documentTypes: [], elementTypes: [], mediaTypes: [], memberTypes: [], templates: [],
    languages: [], webhooks: [],
  };

  function item(alias: string, kind: string, status = "Unchanged"): StatusItem {
    return {
      alias, kind, name: `${alias} name`, folder: "/", status, propertyCount: 0, properties: [],
      tabs: [], groups: [], allowedTemplateAliases: [], allowedChildAliases: [], compositionAliases: [],
    } as unknown as StatusItem;
  }

  function createView(status: unknown): TabView {
    const view = new CodeFirstView() as unknown as TabView;
    view.status = status;
    return view;
  }

  it("render_EmptyCategories_RendersTabsOnlyForCategoriesWithItems", () => {
    // Arrange
    const view = createView({
      ...emptyStatus,
      dataTypes: [item("textString", "DataType"), item("richText", "DataType")],
      documentTypes: [item("article", "DocumentType")],
    });

    // Act
    const output = view.render();

    // Assert
    expect(output).toContain("codeFirst_dataTypesHeadline (2)");
    expect(output).toContain("codeFirst_documentTypesHeadline (1)");
    expect(output).not.toContain("data-tab=media-types");
    expect(output).not.toContain("data-tab=templates");
  });

  it("render_Report_ShowsColorCodedSynchronizationResultsOnly", () => {
    // Arrange
    const view = createView({
      ...emptyStatus,
      definitionCount: 49, dataTypeCount: 20, createdCount: 2, updatedCount: 1, unchangedCount: 46,
      skippedCount: 0, failedCount: 0,
      dataTypes: [item("textString", "DataType")],
    });

    // Act
    const output = view.render();

    // Assert
    expect(output).toContain("summary-metric summary-metric-created data-metric=created");
    expect(output).toContain("summary-metric summary-metric-updated data-metric=updated");
    expect(output).toContain("summary-metric summary-metric-unchanged data-metric=unchanged");
    expect(output).toContain("summary-metric summary-metric-skipped summary-metric-empty data-metric=skipped");
    expect(output).toContain("summary-metric summary-metric-failed summary-metric-empty data-metric=failed");
    expect(output).toContain("<strong>46</strong>");
    expect(output).not.toContain("codeFirst_generatedDefinitions");
    expect(output).not.toContain("<strong>49</strong>");
  });

  it("render_NoReport_OmitsSynchronizationResults", () => {
    // Arrange
    const view = createView({ ...emptyStatus, hasReport: false, dataTypes: [item("textString", "DataType")] });

    // Act
    const output = view.render();

    // Assert
    expect(output).not.toContain("data-metric=");
  });

  it("render_NoFailures_ShowsOnlyFirstTabTable", () => {
    // Arrange
    const view = createView({
      ...emptyStatus,
      dataTypes: [item("textString", "DataType")],
      documentTypes: [item("article", "DocumentType")],
    });

    // Act
    const output = view.render();

    // Assert
    expect(output).toContain("textString name");
    expect(output).not.toContain("article name");
  });

  it("render_TabWithFailure_SelectsFailingTabAndShowsBadge", () => {
    // Arrange
    const view = createView({
      ...emptyStatus,
      dataTypes: [item("textString", "DataType")],
      documentTypes: [item("article", "DocumentType", "Failed")],
    });

    // Act
    const output = view.render();

    // Assert
    expect(output).toContain("article name");
    expect(output).not.toContain("textString name");
    expect(output).toContain('<uui-badge slot="extra" color="danger">1</uui-badge>');
  });

  it("render_ActiveTabNoLongerPresent_FallsBackToDefaultTab", () => {
    // Arrange
    const view = createView({
      ...emptyStatus,
      dataTypes: [item("textString", "DataType")],
    });
    view.activeTab = "webhooks";

    // Act
    const output = view.render();

    // Assert
    expect(output).toContain("textString name");
  });

  it("selectTab_OtherTab_RendersThatTableAndCollapsesExpandedRow", () => {
    // Arrange
    const view = createView({
      ...emptyStatus,
      dataTypes: [item("textString", "DataType")],
      documentTypes: [item("article", "DocumentType")],
    });
    view.expandedAlias = "article";

    // Act
    view.selectTab("document-types");
    const output = view.render();

    // Assert
    expect(view.activeTab).toBe("document-types");
    expect(view.expandedAlias).toBeUndefined();
    expect(output).toContain("article name");
    expect(output).not.toContain("textString name");
  });

  it("render_NoDefinitions_ShowsEmptyMessage", () => {
    // Arrange
    const view = createView(emptyStatus);

    // Act
    const output = view.render();

    // Assert
    expect(output).toContain("codeFirst_noDefinitions");
    expect(output).not.toContain("uui-tab-group");
  });
});

describe("cleanup selection", () => {
  type CleanupView = {
    selectedCleanupKeys: ReadonlySet<string>;
    loadStatus: () => Promise<void>;
    openCleanup: () => Promise<void>;
    applyCleanup: () => Promise<void>;
    toggleCleanupItem: (key: string) => void;
    toggleAllCleanupItems: () => void;
    renderCleanup: () => string;
  };

  const items = [
    { key: "Property::page:manualProperty", kind: "Property", name: "Manual property", alias: "manualProperty", parentAlias: "page" },
    { key: "Property::page:oldProperty", kind: "Property", name: "Old property", alias: "oldProperty", parentAlias: "page" },
    { key: "DocumentType:::oldPage", kind: "DocumentType", name: "Old page", alias: "oldPage" },
  ];

  async function openView(): Promise<CleanupView> {
    vi.mocked(getShorthandumbracocodefirstbackofficeCleanupPreview).mockResolvedValue({
      data: { items },
      response: { ok: true, status: 200 },
    } as never);
    const view = new CodeFirstView() as unknown as CleanupView;
    view.loadStatus = vi.fn().mockResolvedValue(undefined);
    await view.openCleanup();
    return view;
  }

  function checkboxFor(output: string, key: string): string {
    return output.split(`data-key=${key}`)[1].split("</uui-checkbox>")[0];
  }

  it("openCleanup_PreviewLoaded_SelectsEveryItem", async () => {
    // Act
    const view = await openView();
    const output = view.renderCleanup();

    // Assert
    expect([...view.selectedCleanupKeys]).toEqual(items.map((item) => item.key));
    for (const item of items) {
      expect(checkboxFor(output, item.key)).toContain("?checked=true");
    }
  });

  it("toggleCleanupItem_SelectedItem_UnchecksOnlyThatItem", async () => {
    // Arrange
    const view = await openView();

    // Act
    view.toggleCleanupItem("Property::page:manualProperty");
    const output = view.renderCleanup();

    // Assert
    expect(view.selectedCleanupKeys.has("Property::page:manualProperty")).toBe(false);
    expect(view.selectedCleanupKeys.has("Property::page:oldProperty")).toBe(true);
    expect(checkboxFor(output, "Property::page:manualProperty")).toContain("?checked=false");
    expect(checkboxFor(output, "Property::page:oldProperty")).toContain("?checked=true");
  });

  it("toggleCleanupItem_UncheckedItem_ChecksItAgain", async () => {
    // Arrange
    const view = await openView();
    view.toggleCleanupItem("DocumentType:::oldPage");

    // Act
    view.toggleCleanupItem("DocumentType:::oldPage");

    // Assert
    expect(view.selectedCleanupKeys.has("DocumentType:::oldPage")).toBe(true);
  });

  it("toggleAllCleanupItems_AllSelected_ClearsSelectionAndDisablesProceed", async () => {
    // Arrange
    const view = await openView();

    // Act
    view.toggleAllCleanupItems();
    const output = view.renderCleanup();

    // Assert
    expect(view.selectedCleanupKeys.size).toBe(0);
    expect(output.split("codeFirst_cleanupCancel")[1]).toContain("?disabled=true");
  });

  it("toggleAllCleanupItems_SomeSelected_SelectsEveryItem", async () => {
    // Arrange
    const view = await openView();
    view.toggleCleanupItem("Property::page:oldProperty");

    // Act
    view.toggleAllCleanupItems();

    // Assert
    expect([...view.selectedCleanupKeys].sort()).toEqual(items.map((item) => item.key).sort());
  });

  it("applyCleanup_SomeItemsUnchecked_SendsOnlyTheSelectedKeys", async () => {
    // Arrange
    const view = await openView();
    view.toggleCleanupItem("Property::page:manualProperty");
    vi.mocked(postShorthandumbracocodefirstbackofficeCleanup).mockClear();
    vi.mocked(postShorthandumbracocodefirstbackofficeCleanup).mockResolvedValue({
      data: { removedCount: 2, removed: [], failed: [], skipped: [] },
      response: { ok: true, status: 200 },
    } as never);

    // Act
    await view.applyCleanup();

    // Assert
    expect(postShorthandumbracocodefirstbackofficeCleanup).toHaveBeenCalledOnce();
    expect(vi.mocked(postShorthandumbracocodefirstbackofficeCleanup).mock.calls[0][0]?.body).toEqual({
      keys: ["Property::page:oldProperty", "DocumentType:::oldPage"],
    });
  });

  it("applyCleanup_NothingSelected_DoesNotCallTheApi", async () => {
    // Arrange
    const view = await openView();
    view.toggleAllCleanupItems();
    vi.mocked(postShorthandumbracocodefirstbackofficeCleanup).mockClear();

    // Act
    await view.applyCleanup();

    // Assert
    expect(postShorthandumbracocodefirstbackofficeCleanup).not.toHaveBeenCalled();
  });

  it("renderCleanup_ResultWithSkippedItems_ListsTheirReasons", async () => {
    // Arrange
    const view = await openView() as CleanupView & { cleanupResult: unknown };
    view.cleanupResult = {
      removedCount: 0,
      removed: [],
      failed: [],
      skipped: [
        { key: "Group::page:manual", item: { ...items[0], kind: "Group", name: "Manual" }, reason: "Still holds properties." },
        { key: "Property::page:gone", item: null, reason: "No longer obsolete." },
      ],
    };

    // Act
    const output = view.renderCleanup();

    // Assert
    expect(output).toContain("codeFirst_cleanupSkipped");
    expect(output).toContain("Manual: Still holds properties.");
    expect(output).toContain("Property::page:gone: No longer obsolete.");
  });
});
