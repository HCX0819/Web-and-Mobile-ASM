// Client-side versions of the custom validation attributes in Validation/ValidationAttributes.cs.
(function ($) {
    if (!$.validator || !$.validator.unobtrusive) return;
    const v = $.validator, u = $.validator.unobtrusive;

    function otherField(element, name) {
        const prefix = element.name.substr(0, element.name.lastIndexOf('.') + 1);
        const field = name.replace('*.', prefix);
        return $(element.form).find(`[name="${field}"]`);
    }

    function todayIso() {
        const d = new Date();
        return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 10);
    }

    // FutureDate: today or later, optionally within maxdays.
    v.addMethod('futuredate', function (value, element, params) {
        if (!value) return true;
        if (value < todayIso()) return false;
        const max = parseInt(params.maxdays || '0', 10);
        if (max > 0) {
            const limit = new Date(); limit.setDate(limit.getDate() + max);
            const iso = new Date(limit.getTime() - limit.getTimezoneOffset() * 60000).toISOString().slice(0, 10);
            if (value > iso) return false;
        }
        return true;
    });
    u.adapters.add('futuredate', ['maxdays'], o => { o.rules.futuredate = o.params; o.messages.futuredate = o.message; });

    // GreaterThan: compares dates or times as strings in ISO format.
    v.addMethod('greaterthan', function (value, element, params) {
        const other = otherField(element, params.other).val();
        if (!value || !other) return true;
        return value > other;
    });
    u.adapters.add('greaterthan', ['other'], o => { o.rules.greaterthan = o.params; o.messages.greaterthan = o.message; });

    // NotEqualTo
    v.addMethod('notequalto', function (value, element, params) {
        return !value || value !== otherField(element, params.other).val();
    });
    u.adapters.add('notequalto', ['other'], o => { o.rules.notequalto = o.params; o.messages.notequalto = o.message; });

    // RequiredIf: required when another field has the given value (or one of several values separated by "|").
    v.addMethod('requiredif', function (value, element, params) {
        const other = otherField(element, params.other);
        const otherValue = other.is(':radio') ? other.filter(':checked').val() : other.val();
        return params.value.split('|').indexOf(otherValue) < 0 || $.trim(value || '').length > 0;
    });
    u.adapters.add('requiredif', ['other', 'value'], o => { o.rules.requiredif = o.params; o.messages.requiredif = o.message; });

    // PhotoFile: JPG or PNG up to maxbytes.
    v.addMethod('photofile', function (value, element, params) {
        if (!element.files || element.files.length === 0) return true;
        const f = element.files[0];
        return /\.(jpe?g|png)$/i.test(f.name) && /^image\/(jpeg|png)$/.test(f.type) && f.size <= parseInt(params.maxbytes, 10);
    });
    u.adapters.add('photofile', ['maxbytes'], o => { o.rules.photofile = o.params; o.messages.photofile = o.message; });

    // TimeRange: HH:mm between from and to.
    v.addMethod('timerange', function (value, element, params) {
        if (!value) return true;
        const t = value.slice(0, 5);
        return t >= params.from && t <= params.to;
    });
    u.adapters.add('timerange', ['from', 'to'], o => { o.rules.timerange = o.params; o.messages.timerange = o.message; });

    // CardNumber: 16-digit Visa or Mastercard number that passes the Luhn check.
    v.addMethod('cardnumber', function (value) {
        if (!value) return true;
        if (!/^[\d -]+$/.test(value)) return false;
        const d = value.replace(/\D/g, '');
        if (d.length !== 16 || !/^(4|5[1-5]|2[2-7])/.test(d)) return false;
        let sum = 0;
        for (let i = 0; i < d.length; i++) {
            let n = +d[d.length - 1 - i];
            if (i % 2 === 1) { n *= 2; if (n > 9) n -= 9; }
            sum += n;
        }
        return sum % 10 === 0;
    });
    u.adapters.addBool('cardnumber');

    // CardExpiry: MM/YY, this month or later and at most 20 years ahead.
    v.addMethod('cardexpiry', function (value) {
        if (!value) return true;
        const m = /^(0[1-9]|1[0-2])\/(\d{2})$/.exec(value.replace(/\s/g, ''));
        if (!m) return false;
        const months = (2000 + +m[2]) * 12 + +m[1];
        const d = new Date(), now = d.getFullYear() * 12 + d.getMonth() + 1;
        return months >= now && months <= now + 240;
    });
    u.adapters.addBool('cardexpiry');

    // WholeHour: minutes must be 00.
    v.addMethod('wholehour', function (value) { return !value || value.slice(3, 5) === '00'; });
    u.adapters.addBool('wholehour');

    // Re-validate dependent fields when the field they depend on changes.
    $(document).on('change', 'input, select', function () {
        const form = $(this.form);
        if (!form.data('validator')) return;
        form.find('[data-val-greaterthan],[data-val-requiredif],[data-val-notequalto]').each(function () {
            if ($(this).val()) $(this).valid();
        });
    });
})(jQuery);
