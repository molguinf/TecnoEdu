(() => {
    const start = document.getElementById("StartDate");
    const end = document.getElementById("EndDate");
    const feedback = document.getElementById("date-order-feedback");
    if (!start || !end || !feedback) return;

    function validateDates() {
        end.min = start.value;
        const invalid = Boolean(start.value && end.value && end.value < start.value);
        end.setCustomValidity(invalid ? "End date cannot be before start date." : "");
        end.classList.toggle("is-invalid", invalid);
        end.setAttribute("aria-invalid", String(invalid));
        feedback.hidden = !invalid;
    }

    start.addEventListener("input", validateDates);
    end.addEventListener("input", validateDates);
    validateDates();
})();
