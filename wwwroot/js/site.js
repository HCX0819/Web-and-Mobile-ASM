// Shared page behaviour.
$(function () {
    // Ask for confirmation before destructive actions: <form data-confirm="...">
    $(document).on('submit', 'form[data-confirm]', function (e) {
        if (!confirm($(this).data('confirm'))) e.preventDefault();
    });

    // Preview an image before upload: <input type="file" data-preview="#img">
    $(document).on('change', 'input[type=file][data-preview]', function () {
        const target = $($(this).data('preview'));
        if (this.files && this.files[0] && /^image\//.test(this.files[0].type)) {
            const reader = new FileReader();
            reader.onload = e => target.attr('src', e.target.result).removeClass('d-none');
            reader.readAsDataURL(this.files[0]);
        }
    });

    // Auto-submit filter forms when a select changes: <form data-autosubmit>
    $(document).on('change', 'form[data-autosubmit] select', function () { this.form.submit(); });

    // Character counter: <textarea data-counter="1000">
    $('[data-counter]').each(function () {
        const max = $(this).data('counter');
        const counter = $('<small class="text-muted float-end"></small>').insertAfter(this);
        const update = () => counter.text(`${$(this).val().length} / ${max}`);
        $(this).on('input', update); update();
    });

    // Jump to a comment box: <button data-focus-comment="#comment-1">
    $(document).on('click', '[data-focus-comment]', function () {
        const input = document.querySelector($(this).data('focus-comment'));
        if (input) { input.scrollIntoView({ block: 'center', behavior: 'smooth' }); input.focus({ preventScroll: true }); }
    });

    // Bootstrap tooltips
    document.querySelectorAll('[data-bs-toggle="tooltip"]').forEach(el => new bootstrap.Tooltip(el));
});
