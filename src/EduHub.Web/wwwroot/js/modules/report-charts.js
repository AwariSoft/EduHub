function drawReportChart(canvas) {
    if (Chart.getChart(canvas)) return;
    const points = JSON.parse(canvas.dataset.reportChart);
    new Chart(canvas, {
        type: canvas.dataset.chartType || "bar",
        data: {
            labels: points.map(point => point.label),
            datasets: [{
                data: points.map(point => point.value),
                borderColor: "#2563eb",
                backgroundColor: "#2563eb66"
            }]
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            animation: false,
            scales: { y: { beginAtZero: true } },
            plugins: { legend: { display: false } }
        }
    });
}

document.querySelectorAll("[data-report-chart]").forEach(drawReportChart);
// The Instructor course details tabs replace their chart partials after a fetch.
new MutationObserver(records => {
    for (const record of records) {
        for (const node of record.removedNodes) {
            if (node instanceof Element) {
                Chart.getChart(node)?.destroy();
                node.querySelectorAll("[data-report-chart]").forEach(canvas => Chart.getChart(canvas)?.destroy());
            }
        }
        for (const node of record.addedNodes) {
            if (!(node instanceof Element)) continue;
            if (node.matches("[data-report-chart]")) drawReportChart(node);
            node.querySelectorAll("[data-report-chart]").forEach(drawReportChart);
        }
    }
}).observe(document.querySelector("main"), { childList: true, subtree: true });
