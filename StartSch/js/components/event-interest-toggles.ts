import {customElement, property} from "lit/decorators.js";
import {css, html, LitElement, nothing, PropertyValues} from "lit";
import {InterestIndex} from "../interest-index";
import {SignalWatcher} from "@lit-labs/signals";
import tippy, {createSingleton} from "tippy.js";
import * as PushSubscriptions from "../push-subscriptions";

declare global {
    interface HTMLElementTagNameMap {
        'event-interest-toggles': EventInterestToggles;
    }
}

interface EventInterestDto {
    id: number;
    name: string;
}

interface EventInterestDescription {
    type: string;
    icon: string;
    description: string;
}

interface EventInterestGroup {
    icon: string;
    interests: EventInterestDescription[];
}

@customElement('event-interest-toggles')
export class EventInterestToggles extends SignalWatcher(LitElement) {
    static styles = css`
        .warning {
            font-family: var(--md-sys-typescale-body-medium-font);
            font-size: var(--md-sys-typescale-body-medium-size);
            line-height: var(--md-sys-typescale-body-medium-line-height);
            font-weight: var(--md-sys-typescale-body-medium-weight);
            letter-spacing: var(--md-sys-typescale-body-medium-tracking);

            padding: 16px;
            border: 1px solid var(--md-sys-color-outline-variant);
            border-radius: 16px;
        }
    `;

    static interestGroups: EventInterestGroup[] = [
        {
            icon: 'confirmation_number',
            interests: [
                {
                    type: 'PushWhenTicketSalesStartedForEvent',
                    icon: 'mobile_chat',
                    description: 'Értesítés jegyvásárlás kezdetekor',
                },
                {
                    type: 'EmailWhenTicketSalesStartedForEvent',
                    icon: 'mail',
                    description: 'Email jegyvásárlás kezdetekor',
                },
            ],
        },
    ];

    @property({type: Array}) interests: EventInterestDto[] = [];
    @property({type: Boolean}) compact: boolean = false;

    async handleToggled(e: Event) {
        const button = e.target as (EventTarget & { interestId: number; interestName: string });
        const interestId = button.interestId;
        const interestName = button.interestName;
        let selected = InterestIndex.subscriptions.has(interestId);
        selected = !selected;

        if (selected) {
            const registerDeviceForPush =
                interestName.includes('Push')
                && !PushSubscriptions.hasRegisteredDevices.get()
                && !PushSubscriptions.noPushOnThisDevice.get()
                && !PushSubscriptions.pushInterestsFollowed.get()
                && PushSubscriptions.permissionState.get() === "default";

            InterestIndex.subscriptions.add(interestId);
            const followInterest = fetch(`/api/interests/${interestId}/subscriptions`, {
                method: 'PUT',
            });

            if (registerDeviceForPush) {
                const registerPush = PushSubscriptions.registerDevice();
                await Promise.all([followInterest, registerPush]);
            } else {
                await followInterest;
            }
        } else {
            InterestIndex.subscriptions.delete(interestId);
            await fetch(`/api/interests/${interestId}/subscriptions`, {
                method: 'DELETE',
            });
        }
    }

    protected render() {
        if (!this.interests || this.interests.length === 0)
            return nothing;

        const loggedIn = window.isAuthenticated;

        return html`
            ${
                !this.compact && !loggedIn
                    ? html`
                        <p class="warning" style="display: flex; flex-direction: column; gap: 4px; margin: 12px 0">
                            Értesítések beállításához jelentkezz be:
                            <login-and-return-button style="margin-top: 8px"></login-and-return-button>
                        </p>
                    `
                    : nothing
            }

            ${!this.compact ? html`<push-subscription-suggester></push-subscription-suggester>` : nothing}

            <div style="display: flex; flex-direction: column; gap: 8px">
                ${
                    EventInterestToggles.interestGroups.map(group => {
                        const matched = group.interests
                            .map(desc => {
                                const interest = this.interests.find(i => i.name === desc.type);
                                return interest ? [desc, interest] as const : undefined;
                            });
                        if (matched.every(m => !m))
                            return nothing;

                        return html`
                            <div style="display: flex; gap: 2px; align-items: center">
                                <md-icon style="color: var(--md-sys-color-on-surface-variant)">
                                    ${group.icon}
                                </md-icon>
                                ${matched.map(tuple => {
                                    if (!tuple) return nothing;
                                    const [desc, interest] = tuple;
                                    const selected = InterestIndex.subscriptions.has(interest.id);
                                    return html`
                                        <expressive-button
                                            ?soft-disabled="${!loggedIn}"
                                            class="extra-small ${selected ? 'square filled' : 'round neutral'}"
                                            @click="${this.handleToggled}"
                                            .interestId="${interest.id}"
                                            .interestName="${interest.name}"
                                            .description="${desc.description}">
                                            <md-icon>
                                                ${desc.icon}
                                            </md-icon>
                                        </expressive-button>
                                    `;
                                })}
                            </div>
                        `;
                    })
                }
            </div>
        `;
    }

    protected firstUpdated(_changedProperties: PropertyValues) {
        const buttons = this.renderRoot.querySelectorAll("expressive-button");
        if (buttons.length > 0) {
            createSingleton(
                tippy(buttons, {
                    content(element) {
                        return (element as Element & { description: string }).description;
                    },
                }),
            );
        }
    }
}
