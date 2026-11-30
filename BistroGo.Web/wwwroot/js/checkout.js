// Checkout page interactions

document.addEventListener('DOMContentLoaded', function () {
    const csrfToken = document.querySelector('#csrfForm input[name="__RequestVerificationToken"]')?.value || '';
    const confirmModalEl = document.getElementById('confirmOrderModal');
    const confirmModal = confirmModalEl ? new bootstrap.Modal(confirmModalEl) : null;

    // Cart Editing (- / + / ✕) using reusable CartUi
    const tableBody = document.getElementById('checkoutTableBody');
    if (tableBody && window.CartUi) {
        window.CartUi.attachCartTableListeners(tableBody, '', csrfToken, function (data) {
            window.CartUi.renderSection('checkout', data);
            window.CartUi.renderSection('cart', data);

            // Disable Place Order if cart becomes empty
            const hasLines = data.lines && data.lines.length > 0;
            const openBtn = document.getElementById('openConfirmModalBtn');
            if (openBtn) openBtn.disabled = !hasLines || !document.querySelector('input[name="pickupSlotId"]');
        });
    }

    const openModalBtn = document.getElementById('openConfirmModalBtn');
    const submitBtn = document.getElementById('confirmPlaceOrderBtn');
    const checkoutForm = document.getElementById('checkoutForm');
    // ── ASAP: choose the earliest time in the grid ──────────────────
    const asapBtn = document.getElementById('asapBtn');
    const asapStatus = document.getElementById('asapStatus');
    const slotError = document.getElementById('slotError');

    asapBtn?.addEventListener('click', function () {
        // The grid is in time order, so the first option is the earliest bookable one.
        const earliest = document.querySelector('input[name="pickupSlotId"]');
        if (!earliest) return;

        earliest.checked = true;
        slotError?.classList.add('d-none');
        if (asapStatus) asapStatus.textContent = 'Earliest time selected: ' + earliest.dataset.label;
    });

    // Choosing a time by hand clears the error and updates the status line
    document.querySelectorAll('input[name="pickupSlotId"]').forEach(function (radio) {
        radio.addEventListener('change', function () {
            slotError?.classList.add('d-none');
            if (asapStatus) asapStatus.textContent = 'Selected: ' + radio.dataset.label;
        });
    });

    // ── Open Modal ──────────────────────────────────────────────
    openModalBtn?.addEventListener('click', function () {
        // Basic validation before opening
        if (checkoutForm && !checkoutForm.checkValidity()) {
            checkoutForm.reportValidity();
            return;
        }

        // A pickup time must be chosen before the confirm dialog opens
        if (!document.querySelector('input[name="pickupSlotId"]:checked')) {
            document.getElementById('slotError')?.classList.remove('d-none');
            document.getElementById('asapBtn')?.focus();
            return;
        }
        // Set the total in the modal text
        const modalTotalDisplay = document.getElementById('modalTotalDisplay');
        const checkoutTotal = document.getElementById('checkoutTotal');
        if (modalTotalDisplay && checkoutTotal) {
            modalTotalDisplay.textContent = checkoutTotal.textContent;
        }
        confirmModal?.show();
    });

    // ── Submit Order via AJAX ───────────────────────────────────
    submitBtn?.addEventListener('click', async function () {
        submitBtn.disabled = true;
        submitBtn.innerHTML = '<span class="spinner-border spinner-border-sm" role="status" aria-hidden="true"></span> Processing...';

        const formData = new FormData(checkoutForm);
        const body = new URLSearchParams(formData);

        try {
            const response = await fetch('?handler=PlaceOrderJson', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/x-www-form-urlencoded',
                    'RequestVerificationToken': csrfToken
                },
                body: body.toString()
            });

            const data = await response.json();

            if (data.success) {
                confirmModal?.hide();

                // Hide form, show success screen
                document.getElementById('checkoutMainContent')?.classList.add('d-none');
                document.getElementById('checkoutSuccessView')?.classList.remove('d-none');

                if (data.orderId) {
                    const successMessage = document.getElementById('successMessage');
                    if (successMessage) {
                        successMessage.textContent = `Order #${data.orderId} has been received. We'll have it ready shortly!`;
                    }
                }

                // Sync the sidebar and menu badges to 0
                const ticker = document.getElementById('cartTicker');
                if (ticker) ticker.classList.add('d-none');
                const menuBadge = document.getElementById('menuCartBadge');
                if (menuBadge) menuBadge.classList.add('d-none');
            } else {
                alert(data.message || 'Failed to place order.');

                if (data.refreshSlots) {
                    window.location.reload();   // show the fresh list of times that can still be booked
                    return;
                }
                submitBtn.disabled = false;
                submitBtn.textContent = 'Place Order';
            }
        } catch (err) {
            console.error(err);
            alert('An error occurred. Please try again.');
            submitBtn.disabled = false;
            submitBtn.textContent = 'Place Order';
        }
    });
});
