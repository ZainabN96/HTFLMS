(function () {
    'use strict';

    var form = document.getElementById('htfContactForm');
    if (!form) return;

    var msg = document.getElementById('htfMessage');
    var btn = form.querySelector('.htf-contact__send');

    // Message box type karne par khud barh jaye
    function grow() {
        if (!msg) return;
        msg.style.height = 'auto';
        msg.style.height = msg.scrollHeight + 'px';
    }
    if (msg) {
        msg.addEventListener('input', grow);
        grow();
    }

    // Double submit se bachne ke liye
    form.addEventListener('submit', function () {
        if (!form.checkValidity()) return;
        if (btn) {
            btn.disabled = true;
            btn.textContent = 'Sending...';
        }
    });

    document.addEventListener("DOMContentLoaded", function () {

        const selects = document.querySelectorAll(
            ".htf-contact__field--select select"
        );

        selects.forEach(function (select) {

            const wrapper = document.createElement("div");
            wrapper.className = "htf-contact__dropdown";

            const trigger = document.createElement("button");
            trigger.type = "button";
            trigger.className = "htf-contact__dropdown-trigger";
            trigger.setAttribute("aria-haspopup", "listbox");
            trigger.setAttribute("aria-expanded", "false");

            const valueText = document.createElement("span");
            valueText.className = "htf-contact__dropdown-placeholder";
            valueText.textContent = "Select an option";

            const arrow = document.createElement("span");
            arrow.className = "htf-contact__dropdown-arrow";
            arrow.setAttribute("aria-hidden", "true");

            trigger.append(valueText, arrow);

            const menu = document.createElement("div");
            menu.className = "htf-contact__dropdown-menu";
            menu.setAttribute("role", "listbox");
            menu.hidden = true;

            select.querySelectorAll("option").forEach(function (option) {

                if (!option.value || option.disabled) return;

                const item = document.createElement("button");
                item.type = "button";
                item.className = "htf-contact__dropdown-option";
                item.textContent = option.textContent.trim();
                item.dataset.value = option.value;
                item.setAttribute("role", "option");
                item.setAttribute("aria-selected", "false");

                item.addEventListener("click", function () {
                    select.value = option.value;

                    select.dispatchEvent(
                        new Event("change", { bubbles: true })
                    );

                    syncSelectedValue();
                    closeDropdown();
                    trigger.focus();
                });

                menu.appendChild(item);
            });

            function syncSelectedValue() {
                const selectedOption = select.options[select.selectedIndex];
                const hasValue = Boolean(select.value);

                valueText.textContent = hasValue
                    ? selectedOption.textContent.trim()
                    : "Select an option";

                valueText.classList.toggle(
                    "htf-contact__dropdown-placeholder",
                    !hasValue
                );

                menu.querySelectorAll(".htf-contact__dropdown-option")
                    .forEach(function (item) {
                        const isSelected = item.dataset.value === select.value;

                        item.classList.toggle("is-selected", isSelected);
                        item.setAttribute(
                            "aria-selected",
                            String(isSelected)
                        );
                    });
            }

            function closeDropdown() {
                menu.hidden = true;
                wrapper.classList.remove("is-open");
                trigger.setAttribute("aria-expanded", "false");
            }

            function openDropdown() {
                document.querySelectorAll(
                    ".htf-contact__dropdown.is-open"
                ).forEach(function (other) {
                    if (other !== wrapper) {
                        other.querySelector(
                            ".htf-contact__dropdown-menu"
                        ).hidden = true;

                        other.classList.remove("is-open");

                        other.querySelector(
                            ".htf-contact__dropdown-trigger"
                        ).setAttribute("aria-expanded", "false");
                    }
                });

                menu.hidden = false;
                wrapper.classList.add("is-open");
                trigger.setAttribute("aria-expanded", "true");
            }

            trigger.addEventListener("click", function () {
                if (menu.hidden) {
                    openDropdown();
                } else {
                    closeDropdown();
                }
            });

            wrapper.addEventListener("keydown", function (event) {
                if (event.key === "Escape") {
                    closeDropdown();
                    trigger.focus();
                }

                if (event.key === "ArrowDown" && menu.hidden) {
                    event.preventDefault();
                    openDropdown();
                    menu.querySelector(
                        ".htf-contact__dropdown-option"
                    )?.focus();
                }
            });

            document.addEventListener("click", function (event) {
                if (!wrapper.contains(event.target)) {
                    closeDropdown();
                }
            });

            select.addEventListener("change", syncSelectedValue);

            select.parentNode.insertBefore(wrapper, select.nextSibling);

            wrapper.append(trigger, menu);

            // Keep native select in the form for proper submission
            select.classList.add("htf-contact__native-select");

            syncSelectedValue();
        });

    });

})();