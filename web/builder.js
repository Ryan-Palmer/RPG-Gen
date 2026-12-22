import { el, svg } from "./dom.js";
import { icons } from "./icons.js";
export function createTalk(offer, actions) {
    let answers = [];
    let scale;
    let brief;
    const said = el("ol", { class: "talk-said" });
    const now = el("div", { class: "talk-now" });
    const status = el("p", { class: "wizard-hint talk-status", role: "status" });
    const button = (text, act, main = false) => {
        const made = el("button", { type: "button", class: main ? "surprise talk-main" : "talk-choice", text });
        made.addEventListener("click", act);
        return made;
    };
    const show = (...parts) => now.replaceChildren(...parts.filter((part) => part !== null));
    const speech = (text) => el("p", { class: "talk-question", text });
    const remember = (question, words) => said.append(el("li", {}, el("span", { class: "talk-asked", text: question }), " ", el("span", { class: "talk-words", text: words })));
    /** Wait for a call with every button off; a failure is told, and the reader may try again or go on. */
    const waiting = async (what, work) => {
        const controls = Array.from(now.querySelectorAll("button, textarea"));
        controls.forEach((control) => (control.disabled = true));
        status.textContent = what;
        try {
            await work();
            status.textContent = "";
        }
        catch (error) {
            status.textContent = `${error.message} Try again, or go on without it.`;
            controls.forEach((control) => (control.disabled = false));
        }
    };
    const start = () => {
        answers = [];
        scale = undefined;
        brief = undefined;
        status.textContent = "";
        said.replaceChildren();
        show(el("p", {
            class: "wizard-hint talk-intro",
            text: "The storyteller asks about the world, the quest, the people and the places. Answer what you like and leave the rest. At the end it fills the form below.",
        }), button("Talk it over with the storyteller", () => ask(0), true));
    };
    /** Ask topic `index`, or one of its follow-ups; after the last topic, the scale. */
    const ask = (index, followUp, draft = "") => {
        if (index >= offer.Questions.length)
            return askScale();
        const { Topic: topic, Question: opening } = offer.Questions[index];
        const question = followUp?.Question ?? opening;
        const words = el("textarea", { class: "talk-answer", rows: 2, maxlength: offer.MaxAnswer, "aria-label": question });
        words.value = draft;
        const keep = (text) => {
            remember(question, text);
            if (followUp)
                answers = answers.map((answer) => (answer.Topic === topic ? { ...answer, FollowUp: [followUp.Gap, text] } : answer));
            else
                answers = [...answers, { Topic: topic, Words: text }];
        };
        const leave = () => {
            remember(question, "(left to the storyteller)");
            ask(index + 1);
        };
        const send = () => {
            const text = words.value.trim();
            if (!text)
                return words.focus();
            void waiting("The storyteller is thinking…", async () => {
                const reply = await actions.answer(topic, text, followUp?.Gap);
                if (reply.Offer)
                    return offerInstead(text, reply.Offer);
                keep(text);
                if (reply.FollowUp)
                    ask(index, reply.FollowUp);
                else
                    ask(index + 1);
            });
        };
        const offerInstead = (text, nearest) => {
            show(speech("My tales are of swords and spells, and that would not fit one. The nearest I can tell is this:"), el("p", { class: "talk-offer", text: nearest }), el("div", { class: "talk-actions" }, button("Use it", () => (keep(nearest), ask(index + 1)), true), button("Say it another way", () => ask(index, followUp, text)), button("You decide", leave)));
            now.querySelector("button")?.focus();
        };
        words.addEventListener("keydown", (event) => {
            if (event.key !== "Enter" || event.shiftKey || event.isComposing)
                return;
            event.preventDefault();
            send();
        });
        show(speech(question), words, el("div", { class: "talk-actions" }, button("Answer", send, true), button("You decide", leave), button("That is enough", finish)));
        words.focus();
    };
    const askScale = () => {
        const choose = (key, name) => () => {
            scale = key;
            remember("How long a tale?", name);
            finish();
        };
        show(speech("How long a tale?"), ...offer.Scales.map((choice) => el("div", { class: "talk-scale" }, button(choice.Name, choose(choice.Key, choice.Name)), el("span", { class: "wizard-hint", text: choice.About }))), el("div", { class: "talk-actions" }, button("You decide", finish)));
        now.querySelector("button")?.focus();
    };
    const finish = () => {
        if (!answers.length && !scale) {
            start();
            status.textContent = "Nothing asked for: the tale is the storyteller's own.";
            return;
        }
        show(el("div", { class: "talk-actions" }, button("Write it down", write, true), button("Go on without it", start)));
        write();
    };
    const write = () => void waiting("The storyteller is writing it down…", async () => {
        const made = await actions.write({ Answers: answers, Scale: scale });
        brief = made;
        showBrief(made);
        actions.written(made);
    });
    const showBrief = (made) => {
        const entry = (name, about) => el("li", {}, el("strong", { text: name }), ` ${about}`);
        show(el("div", { class: "talk-brief" }, el("p", { class: "talk-premise", text: made.Premise }), el("p", {}, el("span", { class: "wizard-label", text: "The quest " }), made.MainQuest), el("p", { class: "wizard-label", text: "People" }), el("ul", {}, ...made.People.map((person) => entry(person.Name, person.Nature))), el("p", { class: "wizard-label", text: "Places" }), el("ul", {}, ...made.Places.map((place) => entry(place.Name, `${place.About}${place.Safe ? "" : " (dangerous)"}`))), el("p", { class: "wizard-hint", text: offer.Scales.find((choice) => choice.Key === made.Scale)?.Name })), el("div", { class: "talk-actions" }, button("Leave it out", start), button("Talk again", () => (start(), ask(0)))));
    };
    start();
    const root = el("fieldset", { class: "wizard-section talk" }, el("legend", {}, svg(icons.quill, "begin-icon"), "The tale you want"), said, now, status);
    return { root, brief: () => brief };
}
