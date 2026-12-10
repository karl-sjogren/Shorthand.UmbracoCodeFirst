// The property editor UI from Umbraco's "Creating a Property Editor" tutorial, written as a plain ES module
// so it needs no build step. The tutorial builds the same element from TypeScript with Vite.
import { LitElement, css, html } from '@umbraco-cms/backoffice/external/lit';
import { UmbChangeEvent } from '@umbraco-cms/backoffice/event';
import { UmbTextStyles } from '@umbraco-cms/backoffice/style';

const suggestions = [
    'You should take a break',
    'I suggest that you visit the Eiffel Tower',
    'How about starting a book club today or this week?',
    'Are you hungry?',
];

export default class MySuggestionsPropertyEditorUiElement extends LitElement {
    static properties = {
        value: { type: String },
        _placeholder: { state: true },
        _maxChars: { state: true },
    };

    constructor() {
        super();
        this.value = '';
    }

    // <snippet:config>
    // Umbraco passes the Data Type configuration here. The aliases are the
    // settings in umbraco-package.json, and the keys Code First writes.
    set config(config) {
        this._placeholder = config?.getValueByAlias('placeholder');
        this._maxChars = config?.getValueByAlias('maxChars');
    }
    // </snippet:config>

    #onInput(event) {
        this.value = event.target.value;
        this.#dispatchChangeEvent();
    }

    #onSuggestion() {
        const suggestion = suggestions[Math.floor(Math.random() * suggestions.length)];
        this.value = this._maxChars ? suggestion.substring(0, this._maxChars) : suggestion;
        this.#dispatchChangeEvent();
    }

    #dispatchChangeEvent() {
        this.dispatchEvent(new UmbChangeEvent());
    }

    render() {
        return html`
            <uui-input
                id="suggestion-input"
                label="Suggestion"
                .value=${this.value ?? ''}
                .placeholder=${this._placeholder ?? ''}
                .maxlength=${this._maxChars}
                @input=${this.#onInput}></uui-input>
            <div id="wrapper">
                <uui-button look="primary" label="Give me suggestions" @click=${this.#onSuggestion}>
                    Give me suggestions!
                </uui-button>
            </div>
        `;
    }

    static styles = [
        UmbTextStyles,
        css`
            #wrapper {
                margin-top: 10px;
                display: flex;
                gap: 15px;
            }

            #suggestion-input {
                width: 100%;
            }
        `,
    ];
}

customElements.define('my-suggestions-property-editor-ui', MySuggestionsPropertyEditorUiElement);
