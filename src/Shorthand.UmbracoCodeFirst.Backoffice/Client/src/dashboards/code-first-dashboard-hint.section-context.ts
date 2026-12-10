import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UMB_HINT_CONTEXT, type UmbIncomingHintBase } from "@umbraco-cms/backoffice/hint";
import { UmbLocalizationController } from "@umbraco-cms/backoffice/localization-api";
import { CODE_FIRST_DASHBOARD_ALIAS } from "../constants.js";
import type { StatusResponse } from "../types/code-first.types.js";
import { loadCodeFirstStatus } from "../views/code-first-status.js";

const HINT_UNIQUE = "Shorthand.UmbracoCodeFirst.Dashboard.SynchronizationProblems";

/**
 * Returns the badge to show on the Code First dashboard tab, or undefined when the last
 * synchronization has nothing that needs attention. Failures and synchronization errors are
 * red; skipped definitions alone are yellow.
 */
export function getDashboardHint(status: StatusResponse): UmbIncomingHintBase | undefined {
  if (!status.hasReport) {
    return undefined;
  }

  if (status.failedCount > 0 || status.synchronizationError) {
    return { unique: HINT_UNIQUE, text: "!", color: "danger" };
  }

  if (status.skippedCount > 0) {
    return { unique: HINT_UNIQUE, text: "!", color: "warning" };
  }

  return undefined;
}

/**
 * Section context for the Content section that puts a badge on the Code First dashboard tab
 * when the last synchronization failed or skipped definitions. Umbraco shows hints whose path
 * starts with a dashboard alias on that dashboard's tab while the tab is not active.
 */
export class CodeFirstDashboardHintSectionContext extends UmbControllerBase {
  constructor(host: UmbControllerHost) {
    super(host);

    this.consumeContext(UMB_HINT_CONTEXT, (hints) => {
      if (hints) {
        void this.addHint(hints);
      }
    });
  }

  private async addHint(hints: NonNullable<typeof UMB_HINT_CONTEXT.TYPE>): Promise<void> {
    const result = await loadCodeFirstStatus(new UmbLocalizationController(this));
    const hint = result.status ? getDashboardHint(result.status) : undefined;

    hints.removeOne(HINT_UNIQUE);
    if (hint) {
      hints.addOne({ ...hint, path: [CODE_FIRST_DASHBOARD_ALIAS] });
    }
  }
}

export { CodeFirstDashboardHintSectionContext as api };
