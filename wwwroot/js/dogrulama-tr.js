(function ($) {
    if (!$.validator) return;

    $.validator.methods.number = function (value, element) {
        return this.optional(element) || /^-?(?:\d+|\d{1,3}(?:\.\d{3})+)(?:,\d+)?$/.test(value);
    };

    $.validator.methods.range = function (value, element, param) {
        if (this.optional(element)) return true;
        if (!$.validator.methods.number.call(this, value, element)) return false;

        var normalized = value.replace(/\./g, "").replace(",", ".");
        var num = parseFloat(normalized);
        var min = Number(String(param[0]).replace(",", "."));
        var max = Number(String(param[1]).replace(",", "."));
        return num >= min && num <= max;
    };
})(jQuery);