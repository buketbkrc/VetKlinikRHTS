// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.
document.addEventListener("DOMContentLoaded", function () {
    const logo = document.querySelector(".vet-brand-logo");
    if (logo) {
        logo.addEventListener("error", function () {
            logo.style.display = "none";
        });
    }
});