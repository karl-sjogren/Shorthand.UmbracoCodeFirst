import { beforeEach, describe, expect, it, vi } from "vitest";
import type { StatusResponse } from "../types/code-first.types";

type HintContext = {
  addOne: ReturnType<typeof vi.fn>;
  removeOne: ReturnType<typeof vi.fn>;
};

let provideHintContext: ((context: HintContext | undefined) => void) | undefined;

vi.mock("@umbraco-cms/backoffice/class-api", () => ({
  UmbControllerBase: class {
    consumeContext(_token: unknown, callback: (context: HintContext | undefined) => void): void {
      provideHintContext = callback;
    }
  },
}));
vi.mock("@umbraco-cms/backoffice/hint", () => ({ UMB_HINT_CONTEXT: "UmbHintContext" }));
vi.mock("@umbraco-cms/backoffice/localization-api", () => ({
  UmbLocalizationController: class {
    term(key: string): string {
      return key;
    }
  },
}));

const getStatus = vi.fn();
vi.mock("../api/sdk.gen.js", () => ({
  getShorthandumbracocodefirstbackofficeStatus: (...args: unknown[]) => getStatus(...args),
}));

import {
  CodeFirstDashboardHintSectionContext,
  getDashboardHint,
} from "./code-first-dashboard-hint.section-context";

function status(overrides: Partial<StatusResponse> = {}): StatusResponse {
  return {
    definitionCount: 12,
    dataTypeCount: 0,
    documentTypeCount: 0,
    elementTypeCount: 0,
    mediaTypeCount: 0,
    memberTypeCount: 0,
    templateCount: 0,
    createdCount: 0,
    updatedCount: 0,
    unchangedCount: 12,
    skippedCount: 0,
    failedCount: 0,
    completedAt: "2026-11-11T10:00:00Z",
    hasReport: true,
    dataTypes: [],
    documentTypes: [],
    elementTypes: [],
    mediaTypes: [],
    memberTypes: [],
    templates: [],
    ...overrides,
  };
}

function hintContext(): HintContext {
  return { addOne: vi.fn(), removeOne: vi.fn() };
}

async function flushPromises(): Promise<void> {
  await new Promise((resolve) => setTimeout(resolve, 0));
}

describe("getDashboardHint", () => {
  it("getDashboardHint_HealthySynchronization_ReturnsUndefined", () => {
    // Act & Assert
    expect(getDashboardHint(status())).toBeUndefined();
  });

  it("getDashboardHint_NoReport_ReturnsUndefined", () => {
    // Act & Assert
    expect(getDashboardHint(status({ hasReport: false, failedCount: 1 }))).toBeUndefined();
  });

  it("getDashboardHint_FailedDefinitions_ReturnsDangerHint", () => {
    // Act
    const hint = getDashboardHint(status({ failedCount: 2, skippedCount: 1 }));

    // Assert
    expect(hint).toMatchObject({ text: "!", color: "danger" });
  });

  it("getDashboardHint_SynchronizationError_ReturnsDangerHint", () => {
    // Act
    const hint = getDashboardHint(status({ synchronizationError: "Boom" }));

    // Assert
    expect(hint).toMatchObject({ color: "danger" });
  });

  it("getDashboardHint_OnlySkippedDefinitions_ReturnsWarningHint", () => {
    // Act
    const hint = getDashboardHint(status({ skippedCount: 3 }));

    // Assert
    expect(hint).toMatchObject({ text: "!", color: "warning" });
  });
});

describe("CodeFirstDashboardHintSectionContext", () => {
  beforeEach(() => {
    getStatus.mockReset();
    provideHintContext = undefined;
  });

  it("constructor_SynchronizationHasFailures_AddsHintForDashboardTab", async () => {
    // Arrange
    getStatus.mockResolvedValue({ response: { ok: true, status: 200 }, data: status({ failedCount: 1 }) });
    const hints = hintContext();

    // Act
    new CodeFirstDashboardHintSectionContext({} as never);
    provideHintContext?.(hints);
    await flushPromises();

    // Assert
    expect(hints.addOne).toHaveBeenCalledWith(expect.objectContaining({
      color: "danger",
      path: ["Shorthand.UmbracoCodeFirst.Dashboard"],
    }));
  });

  it("constructor_SynchronizationIsHealthy_AddsNoHint", async () => {
    // Arrange
    getStatus.mockResolvedValue({ response: { ok: true, status: 200 }, data: status() });
    const hints = hintContext();

    // Act
    new CodeFirstDashboardHintSectionContext({} as never);
    provideHintContext?.(hints);
    await flushPromises();

    // Assert
    expect(hints.addOne).not.toHaveBeenCalled();
  });

  it("constructor_StatusRequestFails_AddsNoHint", async () => {
    // Arrange
    getStatus.mockResolvedValue({ response: { ok: false, status: 500 }, data: undefined });
    const hints = hintContext();

    // Act
    new CodeFirstDashboardHintSectionContext({} as never);
    provideHintContext?.(hints);
    await flushPromises();

    // Assert
    expect(hints.addOne).not.toHaveBeenCalled();
  });
});
