// Small progressive enhancements. Every page still works when this file does not load.
(function () {
    "use strict";

    // Show UTC times in the visitor's own time zone.
    document.querySelectorAll("[data-local-time]").forEach(function (element) {
        const date = new Date(element.getAttribute("datetime"));
        if (Number.isNaN(date.getTime())) {
            return;
        }
        const options = element.dataset.localTime === "date"
            ? { dateStyle: "medium" }
            : { dateStyle: "medium", timeStyle: "short" };
        element.textContent = new Intl.DateTimeFormat("en-GB", options).format(date);
    });

    // Ask before deleting or cancelling something.
    document.querySelectorAll("form[data-confirm]").forEach(function (form) {
        form.addEventListener("submit", function (event) {
            if (!window.confirm(form.dataset.confirm)) {
                event.preventDefault();
            }
        });
    });

    // Stop an impatient double click on "Place order". The server is protected as well.
    document.querySelectorAll("form[data-submit-once]").forEach(function (form) {
        form.addEventListener("submit", function (event) {
            if (event.defaultPrevented) {
                return;
            }
            const button = form.querySelector("button[type=submit]");
            button.disabled = true;
            button.textContent = "Placing your order…";
        });
    });

    // The browser's Back button can restore the page with that button still disabled.
    window.addEventListener("pageshow", function (event) {
        if (event.persisted) {
            window.location.reload();
        }
    });

    // Product gallery.
    const mainImage = document.getElementById("mainImage");
    document.querySelectorAll("[data-show-image]").forEach(function (button) {
        button.addEventListener("click", function () {
            mainImage.src = button.dataset.showImage;
        });
    });
})();
