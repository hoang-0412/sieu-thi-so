document.addEventListener("DOMContentLoaded", function () {
    // Product detail variant picker
    const variantRadios = document.querySelectorAll('input[name="variantId"]');
    const priceDisplay = document.getElementById("selected-variant-price");
    const skuDisplay = document.getElementById("selected-variant-sku");
    const stockDisplay = document.getElementById("selected-variant-stock");
    const qtyInput = document.getElementById("detail-qty-input");
    const addBtn = document.getElementById("detail-add-btn");

    if (variantRadios.length > 0) {
        const updateVariantUI = (radio) => {
            document.querySelectorAll(".variant-option").forEach(el => el.classList.remove("selected"));
            const box = radio.closest(".variant-option");
            if (box) box.classList.add("selected");

            const price = Number(radio.dataset.price || 0);
            const sku = radio.dataset.sku || "";
            const stock = Number(radio.dataset.stock || 0);
            const vImg = radio.dataset.image || "";
            const mainImg = document.getElementById("detail-main-img");
            if (mainImg && vImg) {
                mainImg.src = vImg;
            }

            if (priceDisplay) priceDisplay.textContent = price.toLocaleString("vi-VN") + "₫";
            if (skuDisplay) skuDisplay.textContent = "SKU: " + sku;
            if (stockDisplay) {
                stockDisplay.textContent = stock > 0 ? `Còn ${stock} sản phẩm` : "Tạm hết hàng";
                stockDisplay.className = stock > 0 ? "badge badge-success" : "badge badge-danger";
            }
            if (qtyInput) {
                qtyInput.max = Math.max(1, stock);
                if (Number(qtyInput.value) > stock && stock > 0) qtyInput.value = stock;
            }
            if (addBtn) {
                addBtn.disabled = stock <= 0;
            }
        };

        variantRadios.forEach(r => {
            r.addEventListener("change", () => updateVariantUI(r));
            if (r.checked) updateVariantUI(r);
        });
    }

    // Gallery thumbnail switcher
    const mainImgEl = document.getElementById("detail-main-img");
    document.querySelectorAll(".detail-thumb-btn").forEach(btn => {
        btn.addEventListener("click", () => {
            if (mainImgEl && btn.dataset.img) mainImgEl.src = btn.dataset.img;
        });
    });

    // Checkout live quote & saved address autofill
    const checkoutForm = document.getElementById("checkout-form");
    if (checkoutForm) {
        const addressSelect = document.getElementById("SavedAddressSelect");
        const provinceInput = document.getElementById("Province");
        const voucherInput = document.getElementById("VoucherCode");
        const applyVoucherBtn = document.getElementById("btn-apply-voucher");
        const paymentRadios = document.querySelectorAll('input[name="PaymentMethod"]');

        if (addressSelect) {
            addressSelect.addEventListener("change", function () {
                const opt = addressSelect.options[addressSelect.selectedIndex];
                if (!opt || !opt.value) return;
                document.getElementById("RecipientName").value = opt.dataset.recipient || "";
                document.getElementById("PhoneNumber").value = opt.dataset.phone || "";
                document.getElementById("Province").value = opt.dataset.province || "";
                document.getElementById("District").value = opt.dataset.district || "";
                document.getElementById("Ward").value = opt.dataset.ward || "";
                document.getElementById("StreetAddress").value = opt.dataset.street || "";
                refreshQuote();
            });
        }

        async function refreshQuote() {
            const province = provinceInput ? provinceInput.value : "";
            const voucher = voucherInput ? voucherInput.value : "";
            const checkedPm = document.querySelector('input[name="PaymentMethod"]:checked');
            const pm = checkedPm ? checkedPm.value : "1";

            try {
                const url = `/Checkout/Quote?province=${encodeURIComponent(province)}&voucherCode=${encodeURIComponent(voucher)}&paymentMethod=${encodeURIComponent(pm)}`;
                const res = await fetch(url);
                if (!res.ok) return;
                const data = await res.json();

                const shipEl = document.getElementById("quote-shipping");
                const regionEl = document.getElementById("quote-region");
                const discEl = document.getElementById("quote-discount");
                const totalEl = document.getElementById("quote-total");
                const msgEl = document.getElementById("quote-voucher-msg");
                const codNotice = document.getElementById("cod-call-notice");

                if (shipEl) shipEl.textContent = Number(data.shippingFee || 0).toLocaleString("vi-VN") + "₫";
                if (regionEl && data.shippingRegion) regionEl.textContent = `(${data.shippingRegion})`;
                if (discEl) discEl.textContent = "-" + Number(data.discountAmount || 0).toLocaleString("vi-VN") + "₫";
                if (totalEl) totalEl.textContent = Number(data.totalAmount || 0).toLocaleString("vi-VN") + "₫";
                if (msgEl) {
                    msgEl.textContent = data.message || "";
                    msgEl.className = data.success ? "text-muted" : "text-danger";
                }
                if (codNotice) {
                    codNotice.style.display = data.requiresCallConfirm ? "block" : "none";
                }
            } catch (e) {
                console.warn("Quote error", e);
            }
        }

        if (provinceInput) provinceInput.addEventListener("change", refreshQuote);
        if (applyVoucherBtn) applyVoucherBtn.addEventListener("click", refreshQuote);
        paymentRadios.forEach(r => r.addEventListener("change", refreshQuote));
    }
});
