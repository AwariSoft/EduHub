// Checkout status page: polls the order status endpoint until the order is Paid, Expired,
// the 60-second window ends, or three consecutive polls fail. Updates a polite live region.
(function () {
    "use strict";

    var root = document.getElementById("checkout-status");
    if (!root) return;

    var pollUrl = root.dataset.pollUrl;
    var intervalMs = parseInt(root.dataset.intervalMs, 10) || 2000;
    var timeoutMs = parseInt(root.dataset.timeoutMs, 10) || 60000;
    var maxFailures = 3;
    var paidStatuses = ["Paid", "PartiallyRefunded", "Refunded"];

    var message = document.getElementById("checkout-status-message");
    var spinner = document.getElementById("checkout-status-spinner");
    var receiptLink = document.getElementById("checkout-receipt-link");
    var retryButton = document.getElementById("checkout-status-retry");

    var startedAt = Date.now();
    var failures = 0;
    var timer = null;

    receiptLink.href = root.dataset.receiptUrl;

    function setMessage(text, tone) {
        message.className = "alert alert-" + tone + " mb-3";
        message.textContent = text;
    }

    function stop() {
        clearTimeout(timer);
        timer = null;
        spinner.hidden = true;
    }

    function finishPaid() {
        stop();
        setMessage("Payment received. Your courses are ready.", "success");
        receiptLink.hidden = false;
    }

    function finishExpired() {
        stop();
        setMessage("This checkout expired before payment was confirmed. Your cart is unchanged; start checkout again.", "warning");
        var cart = document.createElement("a");
        cart.className = "btn btn-primary";
        cart.href = root.dataset.cartUrl;
        cart.textContent = "Return to cart";
        receiptLink.parentNode.insertBefore(cart, receiptLink);
    }

    function finishTimedOut() {
        stop();
        setMessage("We are still confirming your payment. Check My orders in a few minutes.", "warning");
    }

    function finishFailed() {
        stop();
        setMessage("We could not check your payment status. Check your connection and try again.", "danger");
        retryButton.hidden = false;
    }

    function apply(status) {
        if (paidStatuses.indexOf(status) !== -1) return finishPaid();
        if (status === "Expired") return finishExpired();
        schedule();
    }

    function schedule() {
        timer = setTimeout(poll, intervalMs);
    }

    function poll() {
        if (Date.now() - startedAt >= timeoutMs) return finishTimedOut();

        fetch(pollUrl, { headers: { Accept: "application/json" }, cache: "no-store", credentials: "same-origin" })
            .then(function (response) {
                if (!response.ok) throw new Error("HTTP " + response.status);
                return response.json();
            })
            .then(function (data) {
                failures = 0;
                apply(data.status);
            })
            .catch(function () {
                failures += 1;
                if (failures >= maxFailures) return finishFailed();
                schedule();
            });
    }

    retryButton.addEventListener("click", function () {
        retryButton.hidden = true;
        failures = 0;
        startedAt = Date.now();
        setMessage("We are confirming your payment. This usually takes a few seconds.", "info");
        spinner.hidden = false;
        poll();
    });

    apply(root.dataset.status);
})();
