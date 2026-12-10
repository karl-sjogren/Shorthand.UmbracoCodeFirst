import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { css, html, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import logoUrl from "../../../../../resources/logo.svg";
import {
  getShorthandumbracocodefirstbackofficeCleanupPreview,
  postShorthandumbracocodefirstbackofficeCleanup,
} from "../api/sdk.gen.js";
import type {
  CleanupResponse,
  CleanupResult,
  StatusItem,
  StatusResponse,
} from "../types/code-first.types.js";
import {
  formatCompletedAt,
  formatEditorAliases,
  getSynchronizationCssClass,
  getSynchronizationState,
  isInteractiveInteraction,
  sortDefinitions,
} from "./code-first-view.helpers.js";
import {
  kindLocalizationKeys,
  loadCodeFirstStatus,
  statusLocalizationKeys,
} from "./code-first-status.js";
import { GENERATED_SOURCE_MODAL } from "./generated-source-modal.token.js";

type DefinitionTab = {
  id: string;
  labelKey: string;
  items: StatusItem[];
  render: () => unknown;
};

@customElement("shorthand-code-first-view")
export default class ShorthandCodeFirstViewElement extends UmbLitElement {
  @state()
  private status?: StatusResponse;

  @state()
  private error?: string;

  @state()
  private cleanup?: CleanupResponse;

  @state()
  private cleanupResult?: CleanupResult;

  @state()
  private cleanupError?: string;

  @state()
  private cleanupRunning = false;

  @state()
  private selectedCleanupKeys: ReadonlySet<string> = new Set();

  @state()
  private activeTab?: string;

  connectedCallback(): void {
    super.connectedCallback();
    void this.loadStatus();
  }

  private isFailed(definition: StatusItem): boolean {
    return definition.status.toLowerCase() === "failed";
  }

  private formatEditor(definition: StatusItem): string {
    return formatEditorAliases(definition.editorAlias, definition.editorUiAlias);
  }

  override render() {
    if (this.error) {
      return html`<uui-box headline=${this.localize.term("codeFirst_statusHeadline")}>
        <p>${this.error}</p>
      </uui-box>`;
    }

    if (!this.status) {
      return html`<uui-loader></uui-loader>`;
    }

    return html`
      <uui-box class="page-header">
        <div class="header-content">
          <img class="header-logo" src=${logoUrl} alt="" />
          <div class="header-copy">
            <div class="header-title">
              <h1>${this.localize.term("codeFirst_pageTitle")}</h1>
              <span class="library-version">
                ${this.localize.term("codeFirst_version")}:
                ${this.status.version || this.localize.term("codeFirst_versionUnknown")}
              </span>
            </div>
            <p>${this.localize.term("codeFirst_pageDescription")}</p>
            <div class="header-meta">
              <span
                class=${this.status.hasReport
                  ? getSynchronizationCssClass(this.status.failedCount || (this.status.synchronizationError ? 1 : 0))
                  : "sync-status sync-status-pending"}
              >
                <span class="status-dot"></span>
                ${this.getSynchronizationLabel()}
              </span>
              ${this.status.hasReport
                ? html`
                    <span class="last-synchronized">
                      ${this.localize.term("codeFirst_lastSynchronized")}:
                      ${this.formatCompletedAt(this.status.completedAt)}
                    </span>
                  `
                : ""}
            </div>
            ${this.status.synchronizationError
              ? html`<p class="status-error">${this.status.synchronizationError}</p>`
              : ""}
          </div>
          <div class="header-action">
            <uui-button
              look="secondary"
              label=${this.localize.term("codeFirst_cleanupButton")}
              @click=${this.openCleanup}
            ></uui-button>
          </div>
        </div>
        ${this.status.hasReport ? this.renderSynchronizationSummary(this.status) : ""}
      </uui-box>
      ${this.cleanup ? this.renderCleanup() : ""}
      ${this.renderDefinitionTabs()}
    `;
  }

  private getDefinitionTabs(): DefinitionTab[] {
    const status = this.status;
    if (!status) {
      return [];
    }

    const definitionTab = (
      id: string,
      labelKey: string,
      items: StatusItem[],
      showProperties: boolean,
      isTemplate = false,
    ): DefinitionTab => ({
      id,
      labelKey,
      items,
      render: () => this.renderDefinitionTable(
        this.localize.term(labelKey),
        items,
        showProperties,
        isTemplate,
        id,
      ),
    });

    const languages = status.languages ?? [];
    const webhooks = status.webhooks ?? [];
    return [
      definitionTab("data-types", "codeFirst_dataTypesHeadline", status.dataTypes, false),
      definitionTab("document-types", "codeFirst_documentTypesHeadline", status.documentTypes, true),
      definitionTab("element-types", "codeFirst_elementTypesHeadline", status.elementTypes, true),
      definitionTab("media-types", "codeFirst_mediaTypesHeadline", status.mediaTypes, true),
      definitionTab("member-types", "codeFirst_memberTypesHeadline", status.memberTypes, true),
      definitionTab("templates", "codeFirst_templatesHeadline", status.templates, false, true),
      {
        id: "languages",
        labelKey: "codeFirst_languagesHeadline",
        items: languages,
        render: () => this.renderLanguageTable(this.localize.term("codeFirst_languagesHeadline"), languages),
      },
      {
        id: "webhooks",
        labelKey: "codeFirst_webhooksHeadline",
        items: webhooks,
        render: () => this.renderWebhookTable(this.localize.term("codeFirst_webhooksHeadline"), webhooks),
      },
    ].filter((tab) => (tab.items?.length ?? 0) > 0);
  }

  private getActiveTab(tabs: DefinitionTab[]): DefinitionTab | undefined {
    return tabs.find((tab) => tab.id === this.activeTab)
      ?? tabs.find((tab) => tab.items.some((item) => this.isFailed(item)))
      ?? tabs[0];
  }

  private selectTab(id: string): void {
    this.activeTab = id;
    this.expandedAlias = undefined;
  }

  private renderDefinitionTabs() {
    const tabs = this.getDefinitionTabs();
    const active = this.getActiveTab(tabs);
    if (!active) {
      return html`<uui-box><p>${this.localize.term("codeFirst_noDefinitions")}</p></uui-box>`;
    }

    return html`
      <uui-tab-group class="definition-tabs">
        ${tabs.map((tab) => {
          const failedCount = tab.items.filter((item) => this.isFailed(item)).length;
          const label = `${this.localize.term(tab.labelKey)} (${tab.items.length})`;
          return html`
            <uui-tab
              label=${label}
              data-tab=${tab.id}
              ?active=${tab.id === active.id}
              @click=${() => this.selectTab(tab.id)}
            >
              ${label}
              ${failedCount > 0
                ? html`<uui-badge slot="extra" color="danger">${failedCount}</uui-badge>`
                : ""}
            </uui-tab>
          `;
        })}
      </uui-tab-group>
      ${active.render()}
    `;
  }

  private renderCleanup() {
    const items = this.cleanup?.items ?? [];
    const selectedCount = items.filter((item) => this.selectedCleanupKeys.has(item.key)).length;
    const allSelected = items.length > 0 && selectedCount === items.length;
    return html`
      <uui-box class="cleanup-box" headline=${this.localize.term("codeFirst_cleanupHeadline")}>
        <p>${this.localize.term("codeFirst_cleanupDescription")}</p>
        ${this.cleanupError
          ? html`<p class="cleanup-error">${this.cleanupError}</p>`
          : ""}
        ${this.cleanupResult
          ? html`
              <p class="cleanup-result">
                ${this.localize.term(
                  "codeFirst_cleanupCompleted",
                  this.cleanupResult.removedCount,
                )}
              </p>
              ${this.cleanupResult.failed.length > 0
                ? html`
                    <p class="cleanup-error">
                      ${this.localize.term(
                        "codeFirst_cleanupFailed",
                        this.cleanupResult.failed.length,
                      )}
                    </p>
                    <ul>
                      ${this.cleanupResult.failed.map(
                        (failure) =>
                          html`<li>
                            ${failure.item.name}: ${failure.message}
                          </li>`,
                      )}
                    </ul>
                  `
                : ""}
              ${this.cleanupResult.skipped.length > 0
                ? html`
                    <p class="cleanup-skipped">
                      ${this.localize.term(
                        "codeFirst_cleanupSkipped",
                        this.cleanupResult.skipped.length,
                      )}
                    </p>
                    <ul>
                      ${this.cleanupResult.skipped.map(
                        (skipped) =>
                          html`<li>
                            ${skipped.item?.name ?? skipped.key}: ${skipped.reason}
                          </li>`,
                      )}
                    </ul>
                  `
                : ""}
              <uui-button
                look="secondary"
                label=${this.localize.term("codeFirst_cleanupClose")}
                @click=${this.closeCleanup}
              ></uui-button>
            `
          : html`
              <p class="cleanup-count">
                ${this.localize.term("codeFirst_cleanupItemCount", selectedCount, items.length)}
              </p>
              ${items.length > 0
                ? html`
                    <uui-table>
                      <uui-table-head>
                        <uui-table-head-cell class="cleanup-select">
                          <uui-checkbox
                            class="cleanup-select-all"
                            aria-label=${this.localize.term("codeFirst_cleanupSelectAll")}
                            ?checked=${allSelected}
                            .indeterminate=${selectedCount > 0 && !allSelected}
                            @change=${this.toggleAllCleanupItems}
                          ></uui-checkbox>
                        </uui-table-head-cell>
                        <uui-table-head-cell
                          >${this.localize.term("codeFirst_kind")}</uui-table-head-cell
                        >
                        <uui-table-head-cell
                          >${this.localize.term("codeFirst_name")}</uui-table-head-cell
                        >
                        <uui-table-head-cell
                          >${this.localize.term("codeFirst_alias")}</uui-table-head-cell
                        >
                        <uui-table-head-cell
                          >${this.localize.term("codeFirst_parent")}</uui-table-head-cell
                        >
                      </uui-table-head>
                      ${items.map(
                        (item) => html`
                          <uui-table-row>
                            <uui-table-cell class="cleanup-select">
                              <uui-checkbox
                                class="cleanup-select-item"
                                data-key=${item.key}
                                aria-label=${this.localize.term("codeFirst_cleanupSelectItem", item.name)}
                                ?checked=${this.selectedCleanupKeys.has(item.key)}
                                @change=${() => this.toggleCleanupItem(item.key)}
                              ></uui-checkbox>
                            </uui-table-cell>
                            <uui-table-cell>${this.localizeKnownValue(item.kind, kindLocalizationKeys)}</uui-table-cell>
                            <uui-table-cell>${item.name}</uui-table-cell>
                            <uui-table-cell>${item.alias}</uui-table-cell>
                            <uui-table-cell>${item.parentAlias ?? ""}</uui-table-cell>
                          </uui-table-row>
                        `,
                      )}
                    </uui-table>
                  `
                : html`<p>${this.localize.term("codeFirst_cleanupNothing")}</p>`}
              <div class="cleanup-buttons">
                <uui-button
                  look="secondary"
                  label=${this.localize.term("codeFirst_cleanupCancel")}
                  @click=${this.closeCleanup}
                ></uui-button>
                <uui-button
                  look="primary"
                  color="danger"
                  ?disabled=${selectedCount === 0 || this.cleanupRunning}
                  label=${this.cleanupRunning
                    ? this.localize.term("codeFirst_cleanupRunning")
                    : this.localize.term("codeFirst_cleanupProceed")}
                  @click=${this.applyCleanup}
                ></uui-button>
              </div>
            `}
      </uui-box>
    `;
  }

  private renderSynchronizationSummary(status: StatusResponse) {
    return html`
      <div class="summary" aria-label=${this.localize.term("codeFirst_synchronizationResults")}>
        ${this.renderSummaryMetric(status.createdCount, "codeFirst_created", "created")}
        ${this.renderSummaryMetric(status.updatedCount, "codeFirst_updated", "updated")}
        ${this.renderSummaryMetric(status.unchangedCount, "codeFirst_unchanged", "unchanged")}
        ${this.renderSummaryMetric(status.skippedCount, "codeFirst_skipped", "skipped")}
        ${this.renderSummaryMetric(status.failedCount, "codeFirst_failed", "failed")}
      </div>
    `;
  }

  private renderSummaryMetric(value: number, labelKey: string, kind: string) {
    const classes = ["summary-metric", `summary-metric-${kind}`];
    if (value === 0) {
      classes.push("summary-metric-empty");
    }

    return html`
      <div class=${classes.join(" ")} data-metric=${kind}>
        <strong>${value}</strong>
        <span>${this.localize.term(labelKey)}</span>
      </div>
    `;
  }

  private getSynchronizationLabel(): string {
    const state = getSynchronizationState(
      this.status?.hasReport ? this.status.completedAt : undefined,
      (this.status?.failedCount ?? 0) || (this.status?.synchronizationError ? 1 : 0),
    );
    if (state === "pending") {
      return this.localize.term("codeFirst_synchronizationPending");
    }

    return state === "failed"
      ? this.localize.term("codeFirst_synchronizationFailed")
      : this.localize.term("codeFirst_synchronizationComplete");
  }

  private formatCompletedAt(value: string): string {
    return formatCompletedAt(value, this.localize.lang());
  }

  private localizeKnownValue(value: string, keys: Record<string, string>, ignoreCase = false): string {
    const lookup = ignoreCase ? value.toLowerCase() : value;
    return Object.prototype.hasOwnProperty.call(keys, lookup) ? this.localize.term(keys[lookup]) : value;
  }

  private renderDefinitionTable(
    headline: string,
    definitions: StatusItem[],
    showProperties: boolean,
    isTemplate = false,
    tableId = "definitions",
  ) {
    const sortedDefinitions = sortDefinitions(definitions);
    return html`
      <uui-box class="definition-box">
        <table class="definition-table" aria-label=${headline}>
          <thead>
            <tr>
              <th scope="col">${this.localize.term("codeFirst_name")}</th>
              ${showProperties || isTemplate
                ? html`<th scope="col">${this.localize.term("codeFirst_alias")}</th>`
                : ""}
              ${isTemplate ? "" : showProperties
                ? html`<th scope="col">${this.localize.term("codeFirst_properties")}</th>`
                : html`<th scope="col">${this.localize.term("codeFirst_editor")}</th>`}
              <th scope="col">${this.localize.term("codeFirst_folder")}</th>
              <th scope="col">${this.localize.term("codeFirst_status")}</th>
              <th scope="col">${this.localize.term("codeFirst_actions")}</th>
            </tr>
          </thead>
          <tbody>
          ${sortedDefinitions.map(
            (definition, index) => html`
              <tr
                class=${[
                  "definition-row",
                  showProperties ? "expandable-row" : "",
                  this.isFailed(definition) ? "failed-row" : "",
                ].filter(Boolean).join(" ")}
                tabindex=${showProperties ? 0 : -1}
                @click=${(event: MouseEvent) => {
                  if (showProperties && !isInteractiveInteraction(event)) this.toggleDefinition(definition.alias);
                }}
                @keydown=${(event: KeyboardEvent) => {
                  if (showProperties && !isInteractiveInteraction(event) && (event.key === "Enter" || event.key === " ")) {
                    event.preventDefault();
                    this.toggleDefinition(definition.alias);
                  }
                }}
              >
                <td>${definition.name}</td>
                ${showProperties || isTemplate
                  ? html`<td>${definition.alias}</td>`
                  : ""}
                ${isTemplate ? "" : html`<td>
                  ${showProperties
                    ? definition.propertyCount
                    : this.formatEditor(definition)}
                </td>`}
                <td>${definition.folder}</td>
                <td>
                  <span
                    class=${this.isFailed(definition) ? "status-error" : ""}
                  >
                    ${this.isFailed(definition)
                      ? html`<span class="failure-indicator" aria-hidden="true"
                          >!</span
                        >`
                      : ""}
                    ${this.localizeKnownValue(definition.status, statusLocalizationKeys, true)}
                  </span>
                  ${definition.message
                    ? html`<small class=${this.isFailed(definition)
                        ? "status-message status-error"
                        : "status-message"}
                        >${definition.message}</small
                      >`
                    : ""}
                </td>
                <td class="actions-cell">
                  ${this.renderActions(definition, `${tableId}-${index}`)}
                </td>
              </tr>
              ${showProperties && this.expandedAlias === definition.alias
                ? html`
                    <tr class="details-row">
                      <td colspan=${showProperties ? 6 : 5}>
                        ${this.renderProperties(definition)}
                      </td>
                    </tr>
                  `
                : ""}
            `,
          )}
          </tbody>
        </table>
      </uui-box>
    `;
  }


  private renderActions(definition: StatusItem, id: string) {
    if (!definition.backofficeUrl && !definition.generatedSourceId) {
      return "";
    }

    return html`
      <uui-button
        compact
        look="secondary"
        label=${this.localize.term("codeFirst_actionsFor", definition.name)}
        popovertarget=${`code-first-actions-${id}`}
      >...</uui-button>
      <uui-popover-container
        id=${`code-first-actions-${id}`}
        placement="bottom-end"
      >
        <div class="action-menu">
          ${definition.backofficeUrl
            ? html`<a href=${definition.backofficeUrl} @click=${this.closeActionMenu}>
                ${this.localize.term("codeFirst_openInUmbraco")}
              </a>`
            : ""}
          ${definition.generatedSourceId
            ? html`<button type="button" @click=${(event: MouseEvent) => {
                this.closeActionMenu(event);
                void this.openGeneratedSource(definition);
              }}>${this.localize.term("codeFirst_viewGeneratedSource")}</button>`
            : ""}
        </div>
      </uui-popover-container>
    `;
  }

  private renderLanguageTable(headline: string, languages: StatusItem[]) {
    const yes = this.localize.term("codeFirst_yes");
    return html`
      <uui-box class="definition-box">
        <table class="definition-table" aria-label=${headline}>
          <thead>
            <tr>
              <th scope="col">${this.localize.term("codeFirst_name")}</th>
              <th scope="col">${this.localize.term("codeFirst_isoCode")}</th>
              <th scope="col">${this.localize.term("codeFirst_defaultLanguage")}</th>
              <th scope="col">${this.localize.term("codeFirst_mandatoryLanguage")}</th>
              <th scope="col">${this.localize.term("codeFirst_fallbackLanguage")}</th>
              <th scope="col">${this.localize.term("codeFirst_status")}</th>
              <th scope="col">${this.localize.term("codeFirst_actions")}</th>
            </tr>
          </thead>
          <tbody>
          ${sortDefinitions(languages).map(
            (language, index) => html`
              <tr class=${this.isFailed(language) ? "definition-row failed-row" : "definition-row"}>
                <td>${language.name}</td>
                <td>${language.alias}</td>
                <td>${language.language?.isDefault ? yes : ""}</td>
                <td>${language.language?.isMandatory ? yes : ""}</td>
                <td>${language.language?.fallbackIsoCode ?? ""}</td>
                <td>
                  <span class=${this.isFailed(language) ? "status-error" : ""}>
                    ${this.localizeKnownValue(language.status, statusLocalizationKeys, true)}
                  </span>
                  ${language.message
                    ? html`<small class=${this.isFailed(language)
                        ? "status-message status-error"
                        : "status-message"}
                        >${language.message}</small
                      >`
                    : ""}
                </td>
                <td class="actions-cell">
                  ${this.renderActions(language, `languages-${index}`)}
                </td>
              </tr>
            `,
          )}
          </tbody>
        </table>
      </uui-box>
    `;
  }

  private renderWebhookTable(headline: string, webhooks: StatusItem[]) {
    const yes = this.localize.term("codeFirst_yes");
    return html`
      <uui-box class="definition-box">
        <table class="definition-table" aria-label=${headline}>
          <thead>
            <tr>
              <th scope="col">${this.localize.term("codeFirst_name")}</th>
              <th scope="col">${this.localize.term("codeFirst_alias")}</th>
              <th scope="col">${this.localize.term("codeFirst_webhookEvents")}</th>
              <th scope="col">${this.localize.term("codeFirst_webhookContentTypes")}</th>
              <th scope="col">${this.localize.term("codeFirst_webhookEnabled")}</th>
              <th scope="col">${this.localize.term("codeFirst_status")}</th>
              <th scope="col">${this.localize.term("codeFirst_actions")}</th>
            </tr>
          </thead>
          <tbody>
          ${sortDefinitions(webhooks).map(
            (webhook, index) => html`
              <tr class=${this.isFailed(webhook) ? "definition-row failed-row" : "definition-row"}>
                <td>${webhook.name}</td>
                <td>${webhook.alias}</td>
                <td>${(webhook.webhook?.events ?? []).join(", ")}</td>
                <td>${(webhook.webhook?.contentTypeAliases ?? []).length > 0
                  ? (webhook.webhook?.contentTypeAliases ?? []).join(", ")
                  : this.localize.term("codeFirst_webhookAllContentTypes")}</td>
                <td>${webhook.webhook?.enabled ? yes : ""}</td>
                <td>
                  <span class=${this.isFailed(webhook) ? "status-error" : ""}>
                    ${this.localizeKnownValue(webhook.status, statusLocalizationKeys, true)}
                  </span>
                  ${webhook.message
                    ? html`<small class=${this.isFailed(webhook)
                        ? "status-message status-error"
                        : "status-message"}
                        >${webhook.message}</small
                      >`
                    : ""}
                </td>
                <td class="actions-cell">
                  ${this.renderActions(webhook, `webhooks-${index}`)}
                </td>
              </tr>
            `,
          )}
          </tbody>
        </table>
      </uui-box>
    `;
  }

  private renderProperties(definition: StatusItem) {
    return html`
      <div class="property-details">
        ${this.renderDefinitionSettings(definition)}
        ${definition.properties.length === 0
          ? html`<p>${this.localize.term("codeFirst_noProperties")}</p>`
          : ""}
        ${definition.properties.length > 0
          ? html`
        <strong
          >${this.localize.term("codeFirst_propertiesFor", definition.name)}</strong
        >
        <uui-table>
          <uui-table-head>
            <uui-table-head-cell
              >${this.localize.term("codeFirst_name")}</uui-table-head-cell
            >
            <uui-table-head-cell
              >${this.localize.term("codeFirst_alias")}</uui-table-head-cell
            >
            <uui-table-head-cell
              >${this.localize.term("codeFirst_dataType")}</uui-table-head-cell
            >
            <uui-table-head-cell
              >${this.localize.term("codeFirst_layout")}</uui-table-head-cell
            >
            <uui-table-head-cell
              >${this.localize.term("codeFirst_validation")}</uui-table-head-cell
            >
          </uui-table-head>
          ${definition.properties.map(
            (property) => html`
              <uui-table-row>
                <uui-table-cell>
                  <strong>${property.name}</strong>
                  ${property.description
                    ? html`<small>${property.description}</small>`
                    : ""}
                  ${property.variations
                    ? html`<small>${this.localize.term("codeFirst_variesBy", property.variations)}</small>`
                    : ""}
                  ${property.isSensitive
                    ? html`<small>${this.localize.term("codeFirst_sensitive")}</small>`
                    : ""}
                  ${property.memberCanEdit
                    ? html`<small>${this.localize.term("codeFirst_memberCanEdit")}</small>`
                    : ""}
                  ${property.memberCanView
                    ? html`<small>${this.localize.term("codeFirst_memberCanView")}</small>`
                    : ""}
                </uui-table-cell>
                <uui-table-cell>${property.alias}</uui-table-cell>
                <uui-table-cell>${property.dataTypeAlias || property.dataTypeKey}</uui-table-cell>
                <uui-table-cell>
                  ${property.tabName ?? property.tabAlias ?? ""}
                  ${property.groupName ?? property.groupAlias
                    ? html` / ${property.groupName ?? property.groupAlias}`
                    : ""}
                </uui-table-cell>
                <uui-table-cell>
                  ${property.mandatory
                    ? this.localize.term("codeFirst_mandatory")
                    : ""}
                  ${property.mandatory && property.mandatoryMessage
                    ? html`<small>${property.mandatoryMessage}</small>`
                    : ""}
                  ${property.validationExpression
                    ? html`<small
                        >${property.validationExpression}${property
                          .validationMessage
                          ? ` - ${property.validationMessage}`
                          : ""}</small
                      >`
                    : ""}
                </uui-table-cell>
              </uui-table-row>
            `,
          )}
        </uui-table>
          `
          : ""}
      </div>
    `;
  }

  private renderDefinitionSettings(definition: StatusItem) {
    const layout = [...definition.tabs, ...definition.groups];
    const hasSettings =
      Boolean(definition.description) ||
      Boolean(definition.icon) ||
      definition.allowAsRoot ||
      definition.allowInLibrary ||
      Boolean(definition.variations) ||
      Boolean(definition.collection) ||
      Boolean(definition.historyCleanup) ||
      Boolean(definition.defaultTemplateAlias) ||
      definition.allowedTemplateAliases.length > 0 ||
      definition.allowedChildAliases.length > 0 ||
      definition.compositionAliases.length > 0 ||
      layout.length > 0;

    if (!hasSettings) {
      return "";
    }

    return html`
      <div class="definition-settings">
        <strong>${this.localize.term("codeFirst_settings")}</strong>
        ${definition.description
          ? html`<p>${definition.description}</p>`
          : ""}
        <dl>
          ${definition.icon
            ? html`<dt>${this.localize.term("codeFirst_icon")}</dt>
                <dd class="definition-icon">
                  <umb-icon name=${definition.icon} aria-hidden="true"></umb-icon>
                  ${definition.icon}
                </dd>`
            : ""}
          ${definition.allowAsRoot
            ? html`<dt>${this.localize.term("codeFirst_allowedAsRoot")}</dt><dd>${this.localize.term("codeFirst_yes")}</dd>`
            : ""}
          ${definition.allowInLibrary
            ? html`<dt>${this.localize.term("codeFirst_allowedInLibrary")}</dt><dd>${this.localize.term("codeFirst_yes")}</dd>`
            : ""}
          ${definition.variations
            ? html`<dt>${this.localize.term("codeFirst_variations")}</dt><dd>${definition.variations}</dd>`
            : ""}
          ${definition.collection
            ? html`<dt>${this.localize.term("codeFirst_collection")}</dt>
                <dd>${[
                  definition.collection.list ? this.localize.term("codeFirst_collectionList") : "",
                  definition.collection.grid ? this.localize.term("codeFirst_collectionGrid") : "",
                ].filter(Boolean).join(", ")} (${this.localize.term("codeFirst_collectionPageSize", definition.collection.pageSize)})</dd>`
            : ""}
          ${definition.historyCleanup
            ? html`<dt>${this.localize.term("codeFirst_historyCleanup")}</dt>
                <dd>${this.formatHistoryCleanup(definition.historyCleanup)}</dd>`
            : ""}
          ${definition.defaultTemplateAlias
            ? html`<dt>${this.localize.term("codeFirst_defaultTemplate")}</dt><dd>${definition.defaultTemplateAlias}</dd>`
            : ""}
        </dl>
        ${this.renderAliasList(
          "codeFirst_allowedTemplates",
          definition.allowedTemplateAliases,
        )}
        ${this.renderAliasList(
          "codeFirst_allowedChildren",
          definition.allowedChildAliases,
        )}
        ${this.renderAliasList(
          "codeFirst_compositions",
          definition.compositionAliases,
        )}
        ${layout.length > 0
          ? html`<p>
              <strong>${this.localize.term("codeFirst_layout")}</strong>:
              ${layout.map((item) => `${item.name} (${item.alias})`).join(", ")}
            </p>`
          : ""}
      </div>
    `;
  }

  private formatHistoryCleanup(
    cleanup: NonNullable<StatusItem["historyCleanup"]>,
  ) {
    if (cleanup.preventCleanup) {
      return this.localize.term("codeFirst_historyCleanupPrevented");
    }

    const days = (value: number | null | undefined) =>
      value === null || value === undefined
        ? this.localize.term("codeFirst_historyCleanupGlobal")
        : String(value);

    return [
      this.localize.term(
        "codeFirst_historyCleanupKeepAll",
        days(cleanup.keepAllVersionsNewerThanDays),
      ),
      this.localize.term(
        "codeFirst_historyCleanupKeepLatest",
        days(cleanup.keepLatestVersionPerDayForDays),
      ),
    ].join(", ");
  }

  private renderAliasList(labelKey: string, aliases: string[]) {
    return aliases.length > 0
      ? html`<p><strong>${this.localize.term(labelKey)}</strong>: ${aliases.join(", ")}</p>`
      : "";
  }

  @state()
  private expandedAlias?: string;

  private closeActionMenu(event: Event): void {
    (event.currentTarget as HTMLElement).closest("uui-popover-container")?.hidePopover();
  }

  private async openGeneratedSource(definition: StatusItem): Promise<void> {
    if (!definition.generatedSourceId) return;
    await umbOpenModal(this, GENERATED_SOURCE_MODAL, {
      data: { id: definition.generatedSourceId, name: definition.name },
    }).catch(() => undefined);
  }

  private toggleDefinition(alias: string): void {
    this.expandedAlias = this.expandedAlias === alias ? undefined : alias;
    this.requestUpdate();
  }

  private async loadStatus(): Promise<void> {
    const result = await loadCodeFirstStatus(this.localize);
    if (result.status) {
      this.status = result.status;
    } else {
      this.error = result.error;
    }
  }

  private async openCleanup(): Promise<void> {
    this.cleanupError = undefined;
    this.cleanupResult = undefined;
    try {
      const result = await getShorthandumbracocodefirstbackofficeCleanupPreview({ throwOnError: false });
      if (!result.response?.ok || !result.data) {
        throw new Error(
          this.localize.term(
            "codeFirst_cleanupRequestFailed",
            result.response?.status ?? 0,
          ),
        );
      }

      this.cleanup = result.data as unknown as CleanupResponse;
      // Everything starts selected; the user unchecks what should stay, such as properties added by hand.
      this.selectedCleanupKeys = new Set(this.cleanup.items.map((item) => item.key));
    } catch (error) {
      this.cleanupError =
        error instanceof Error
          ? error.message
          : this.localize.term("codeFirst_cleanupRequestFailedGeneric");
      this.cleanup = { items: [] };
      this.selectedCleanupKeys = new Set();
    }
  }

  private closeCleanup(): void {
    this.cleanup = undefined;
    this.cleanupResult = undefined;
    this.cleanupError = undefined;
    this.selectedCleanupKeys = new Set();
  }

  private toggleCleanupItem(key: string): void {
    const selected = new Set(this.selectedCleanupKeys);
    if (!selected.delete(key)) {
      selected.add(key);
    }

    this.selectedCleanupKeys = selected;
  }

  private toggleAllCleanupItems(): void {
    const items = this.cleanup?.items ?? [];
    const allSelected = items.every((item) => this.selectedCleanupKeys.has(item.key));
    this.selectedCleanupKeys = allSelected
      ? new Set()
      : new Set(items.map((item) => item.key));
  }

  private async applyCleanup(): Promise<void> {
    const keys = (this.cleanup?.items ?? [])
      .map((item) => item.key)
      .filter((key) => this.selectedCleanupKeys.has(key));
    if (keys.length === 0) {
      return;
    }

    this.cleanupRunning = true;
    this.cleanupError = undefined;
    try {
      const result = await postShorthandumbracocodefirstbackofficeCleanup({
        body: { keys },
        throwOnError: false,
      });
      if (!result.response?.ok || !result.data) {
        throw new Error(
          this.localize.term(
            "codeFirst_cleanupRequestFailed",
            result.response?.status ?? 0,
          ),
        );
      }

      this.cleanupResult = result.data as unknown as CleanupResult;
      await this.loadStatus();
    } catch (error) {
      this.cleanupError =
        error instanceof Error
          ? error.message
          : this.localize.term("codeFirst_cleanupRequestFailedGeneric");
    } finally {
      this.cleanupRunning = false;
    }
  }

  static override styles = css`
    :host {
      display: block;
      padding: var(--uui-size-layout-1);
      --code-first-danger-text: color-mix(in srgb, var(--uui-color-danger) 55%, var(--uui-color-text));
      --code-first-positive-text: color-mix(in srgb, var(--uui-color-positive) 55%, var(--uui-color-text));
      --code-first-warning-text: color-mix(in srgb, var(--uui-color-warning) 55%, var(--uui-color-text));
      --code-first-default-text: color-mix(in srgb, var(--uui-color-default) 55%, var(--uui-color-text));
    }

    uui-box {
      margin-bottom: var(--uui-size-layout-1);
    }

    .page-header {
      display: block;
      padding: var(--uui-size-layout-1);
    }

    .header-content {
      display: flex;
      align-items: flex-start;
      gap: var(--uui-size-4);
      min-width: 0;
    }

    .header-action {
      display: flex;
      flex: 0 0 auto;
      align-items: flex-start;
      margin-left: auto;
    }

    @media (max-width: 600px) {
      .header-content {
        flex-wrap: wrap;
      }

      .header-action {
        width: 100%;
        margin-left: 0;
      }
    }

    .definition-tabs {
      margin-bottom: var(--uui-size-space-4, var(--uui-size-3));
    }

    .cleanup-box {
      border: 2px solid var(--uui-color-danger);
    }

    .cleanup-buttons {
      display: flex;
      justify-content: flex-end;
      gap: var(--uui-size-3);
      margin-top: var(--uui-size-layout-1);
    }

    .cleanup-error {
      color: var(--code-first-danger-text);
    }

    .cleanup-result {
      color: var(--code-first-positive-text);
      font-weight: 700;
    }

    .cleanup-skipped {
      font-weight: 700;
    }

    .cleanup-select {
      width: 1%;
    }

    .header-logo {
      display: block;
      flex: 0 0 auto;
      box-sizing: border-box;
      width: 7rem;
      height: auto;
      padding: var(--uui-size-2);
      border-radius: var(--uui-border-radius);
      background: #171b20;
    }

    .header-title {
      display: flex;
      align-items: baseline;
      flex-wrap: wrap;
      gap: var(--uui-size-2) var(--uui-size-3);
    }

    .header-title h1 {
      margin: 0;
      font-size: var(--uui-type-h3-size);
      line-height: 1.2;
    }

    .library-version {
      color: var(--uui-color-text-alt);
      font-size: 0.875rem;
    }

    .header-copy p {
      max-width: 42rem;
      margin: var(--uui-size-2) 0;
      color: var(--uui-color-text-alt);
    }

    .header-meta {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-3);
      align-items: center;
      color: var(--uui-color-text-alt);
      font-size: 0.875rem;
    }

    a,
    a:visited {
      color: var(--uui-color-interactive);
    }

    a:hover {
      color: var(--uui-color-interactive-emphasis);
    }

    .sync-status {
      display: inline-flex;
      gap: var(--uui-size-2);
      align-items: center;
      color: var(--code-first-positive-text);
      font-weight: 700;
    }

    .sync-status-error,
    .status-error,
    .header-copy p.status-error {
      color: var(--code-first-danger-text);
    }

    .sync-status-pending {
      color: var(--uui-color-text);
    }

    .status-dot {
      width: 0.5rem;
      height: 0.5rem;
      border-radius: 50%;
      background: currentColor;
    }

    .summary {
      display: grid;
      grid-template-columns: repeat(5, minmax(5rem, 1fr));
      gap: var(--uui-size-3);
      margin-top: var(--uui-size-layout-1);
    }

    .summary-metric {
      --code-first-metric-color: var(--uui-color-text-alt);
      display: flex;
      flex-direction: column;
      justify-content: center;
      padding: var(--uui-size-3) var(--uui-size-4);
      border: 1px solid var(--uui-color-border);
      border-left: 4px solid var(--code-first-metric-color);
      border-radius: var(--uui-border-radius);
      color: var(--code-first-metric-color);
    }

    .summary-metric-created {
      --code-first-metric-color: var(--code-first-positive-text);
    }

    .summary-metric-updated {
      --code-first-metric-color: var(--code-first-default-text);
    }

    .summary-metric-unchanged {
      --code-first-metric-color: var(--uui-color-border-emphasis);
      color: var(--uui-color-text-alt);
    }

    .summary-metric-skipped {
      --code-first-metric-color: var(--code-first-warning-text);
    }

    .summary-metric-failed {
      --code-first-metric-color: var(--code-first-danger-text);
    }

    .summary-metric-empty {
      --code-first-metric-color: var(--uui-color-border-emphasis);
      color: var(--uui-color-text-alt);
    }

    .summary-metric strong {
      font-size: 1.5rem;
      line-height: 1;
    }

    .summary-metric span {
      margin-top: var(--uui-size-1);
      font-size: 0.75rem;
    }

    .summary-metric-empty strong,
    .summary-metric-unchanged strong {
      color: var(--uui-color-text);
    }

    @media (max-width: 900px) {
      .summary {
        grid-template-columns: repeat(3, minmax(4rem, 1fr));
      }

      .summary-metric {
        padding: var(--uui-size-2) var(--uui-size-3);
      }
    }

    .expandable-row {
      cursor: pointer;
    }

    .definition-table {
      width: 100%;
      border-spacing: 0;
      border: var(--uui-box-border-width, 1px) solid var(--uui-color-divider-standalone);
      border-radius: var(--uui-border-radius-3);
      background: var(--uui-color-surface);
    }

    .definition-table > thead > tr > th,
    .definition-table > tbody > tr > td {
      height: var(--uui-table-cell-height, var(--uui-size-12));
      padding: var(--uui-table-cell-padding, var(--uui-size-3) var(--uui-size-5));
      text-align: left;
      vertical-align: middle;
    }

    .definition-table > thead {
      position: sticky;
      top: 0;
      z-index: 1;
      background: var(--uui-color-surface);
    }

    .definition-table > tbody > tr > td {
      border-top: 1px solid var(--uui-color-border);
    }

    .definition-row:focus-visible {
      outline: calc(2px * var(--uui-show-focus-outline, 1)) solid var(--uui-color-focus);
      outline-offset: -4px;
    }

    .definition-table .actions-cell {
      width: 1%;
      text-align: right;
      white-space: nowrap;
    }

    .action-menu {
      display: flex;
      flex-direction: column;
      min-width: 12rem;
      padding: var(--uui-size-2);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
      box-shadow: var(--uui-shadow-depth-3);
    }

    .action-menu a,
    .action-menu button {
      display: block;
      padding: var(--uui-size-3);
      border: 0;
      border-radius: var(--uui-border-radius);
      background: transparent;
      color: var(--uui-color-text);
      font: inherit;
      text-align: left;
      text-decoration: none;
      cursor: pointer;
    }

    .action-menu a:hover,
    .action-menu button:hover {
      background: var(--uui-color-surface-alt);
    }

    .failed-row {
      background: color-mix(
        in srgb,
        var(--uui-color-danger) 6%,
        transparent
      );
    }

    .details-row {
      background: var(--uui-color-surface-alt);
    }

    .property-details {
      padding: var(--uui-size-2);
    }

    .definition-icon {
      display: flex;
      align-items: center;
      gap: var(--uui-size-2);
    }

    uui-table {
      width: 100%;
    }

    uui-table small,
    .definition-table small {
      display: block;
      color: var(--uui-color-text-alt);
      white-space: normal;
    }

    .definition-table small.status-message:not(.status-error) {
      color: inherit;
    }

    .definition-table small.status-message.status-error {
      color: var(--code-first-danger-text);
    }

    .failure-indicator {
      display: inline-grid;
      place-items: center;
      width: 1rem;
      height: 1rem;
      margin-right: var(--uui-size-1);
      border-radius: 50%;
      color: var(--uui-color-surface);
      background: var(--code-first-danger-text);
      font-size: 0.75rem;
      font-weight: 700;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "shorthand-code-first-view": ShorthandCodeFirstViewElement;
  }
}
