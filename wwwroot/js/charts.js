// AF-16: Chart.js helpers. Series colours follow a fixed categorical order (never cycled),
// thin marks, rounded bar ends, a 2px surface gap between stacked segments, recessive grid.
window.ccCharts = (function () {
    const palette = ['#257de0', '#f47230', '#00b894', '#f2a600', '#ee7fac', '#008a17', '#6a4ce2', '#ec4647'];
    const text = '#475569', grid = '#e2e8f0';

    if (window.Chart) {
        Chart.defaults.font.family = getComputedStyle(document.body).fontFamily;
        Chart.defaults.color = text;
        Chart.defaults.plugins.legend.labels.usePointStyle = true;
        Chart.defaults.plugins.legend.labels.pointStyle = 'rectRounded';
        Chart.defaults.plugins.tooltip.backgroundColor = '#0f172a';
        Chart.defaults.plugins.tooltip.padding = 10;
        Chart.defaults.plugins.tooltip.cornerRadius = 6;
    }

    function axes(stacked, money) {
        return {
            x: { stacked, grid: { display: false }, border: { color: grid } },
            y: {
                stacked, beginAtZero: true, border: { display: false }, grid: { color: grid },
                ticks: { precision: 0, callback: v => money ? 'RM ' + Number(v).toLocaleString() : v }
            }
        };
    }

    function bar(canvas, labels, series, opts = {}) {
        return new Chart(canvas, {
            type: 'bar',
            data: {
                labels,
                datasets: series.map((s, i) => ({
                    label: s.label, data: s.data,
                    backgroundColor: palette[i % palette.length],
                    borderColor: '#ffffff', borderWidth: opts.stacked ? { top: 2 } : 0,
                    borderRadius: opts.stacked ? 0 : 4, borderSkipped: 'start',
                    maxBarThickness: 44, categoryPercentage: 0.7, barPercentage: 0.9
                }))
            },
            options: {
                responsive: true, maintainAspectRatio: false,
                interaction: { mode: 'index', intersect: false },
                plugins: {
                    legend: { display: series.length > 1, position: 'top', align: 'start' },
                    tooltip: { callbacks: { label: c => ` ${c.dataset.label}: ${opts.money ? 'RM ' + Number(c.raw).toFixed(2) : c.raw}` } }
                },
                scales: axes(!!opts.stacked, !!opts.money)
            }
        });
    }

    function line(canvas, labels, series, opts = {}) {
        return new Chart(canvas, {
            type: 'line',
            data: {
                labels,
                datasets: series.map((s, i) => ({
                    label: s.label, data: s.data,
                    borderColor: palette[i % palette.length], backgroundColor: palette[i % palette.length],
                    borderWidth: 2, pointRadius: 4, pointHoverRadius: 6, pointBorderColor: '#fff', pointBorderWidth: 2, tension: 0.25
                }))
            },
            options: {
                responsive: true, maintainAspectRatio: false,
                interaction: { mode: 'index', intersect: false },
                plugins: {
                    legend: { display: series.length > 1, position: 'top', align: 'start' },
                    tooltip: { callbacks: { label: c => ` ${c.dataset.label}: ${opts.money ? 'RM ' + Number(c.raw).toFixed(2) : c.raw}` } }
                },
                scales: axes(false, !!opts.money)
            }
        });
    }

    return { palette, bar, line };
})();
