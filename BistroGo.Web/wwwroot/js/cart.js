// Cart and checkout shared UI & modal interactions

const CartUi = {
    escapeHtml: function (str) {
        if (typeof document !== 'undefined' && document.createElement) {
            const div = document.createElement('div');
            div.textContent = str || '';
            return div.innerHTML;
        }
        return String(str || '')
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;')
            .replace(/'/g, '&#39;');
    },

    renderLineItems: function (tbodyEl, lines) {
        tbodyEl.innerHTML = '';
        if (!lines) return;

        for (const line of lines) {
            const tr = document.createElement('tr');
            tr.setAttribute('data-menu-item-id', line.menuItemId);
            tr.innerHTML = `
                <td>${this.escapeHtml(line.itemName)}</td>
                <td class="text-end">$${line.unitPrice.toFixed(2)}</td>
                <td class="text-center">
                    <div class="d-flex justify-content-center gap-1">
                        <button type="button" class="btn btn-sm btn-outline-primary js-qty-decrease">−</button>
                        <span class="px-2 align-self-center js-qty">${line.quantity}</span>
                        <button type="button" class="btn btn-sm btn-outline-primary js-qty-increase">+</button>
                    </div>
                </td>
                <td class="text-end js-line-total">$${line.total.toFixed(2)}</td>
                <td class="text-end">
                    <button type="button" class="btn btn-sm btn-link text-danger p-0 js-remove-line" title="Remove">✕</button>
                </td>`;
            tbodyEl.appendChild(tr);
        }
    },

    updateTotals: function (prefix, data) {
        const subtotalEl = document.getElementById(`${prefix}Subtotal`);
        if (subtotalEl && data.subtotal != null) {
            subtotalEl.textContent = '$' + data.subtotal.toFixed(2);
        }

        const discountRow = document.getElementById(`${prefix}DiscountRow`);
        const discountEl = document.getElementById(`${prefix}Discount`);
        if (data.discountAmount != null && data.discountAmount > 0) {
            if (discountEl) discountEl.textContent = '-$' + data.discountAmount.toFixed(2);
            if (discountRow) discountRow.classList.remove('d-none');
        } else if (discountRow) {
            discountRow.classList.add('d-none');
        }

        const taxEl = document.getElementById(`${prefix}Tax`);
        if (taxEl && data.tax != null) {
            taxEl.textContent = '$' + data.tax.toFixed(2);
        }

        const totalEl = document.getElementById(`${prefix}Total`);
        if (totalEl && data.total != null) {
            totalEl.textContent = '$' + data.total.toFixed(2);
        }
    },

    updateBadges: function (count) {
        const cartTicker = document.getElementById('cartTicker');
        if (cartTicker) {
            cartTicker.textContent = count;
            cartTicker.classList.toggle('d-none', count === 0);
        }
        const menuBadge = document.getElementById('menuCartBadge');
        if (menuBadge) {
            menuBadge.textContent = count;
            menuBadge.classList.toggle('d-none', count === 0);
        }
    },

    renderSection: function (prefix, data) {
        const table = document.getElementById(`${prefix}Table`);
        const emptyState = document.getElementById(`${prefix}EmptyState`);
        const tableBody = document.getElementById(`${prefix}TableBody`);

        const hasLines = data.lines && data.lines.length > 0;
        if (table) table.classList.toggle('d-none', !hasLines);
        if (emptyState) emptyState.classList.toggle('d-none', hasLines);

        if (tableBody) {
            this.renderLineItems(tableBody, data.lines);
        }

        this.updateTotals(prefix, data);

        const count = data.itemCount != null
            ? data.itemCount
            : (data.lines ? data.lines.reduce((s, l) => s + l.quantity, 0) : 0);
        this.updateBadges(count);

        const itemCountEl = document.getElementById(`${prefix}ItemCount`);
        if (itemCountEl) {
            itemCountEl.textContent = count + ' items';
        }
    },

    attachCartTableListeners: function (tableBodyEl, endpointBase, csrfToken, onUpdated) {
        if (!tableBodyEl) return;

        const self = this;
        tableBodyEl.addEventListener('click', async function (e) {
            const row = e.target.closest('tr');
            if (!row) return;

            const menuItemId = parseInt(row.getAttribute('data-menu-item-id'), 10);
            const qtySpan = row.querySelector('.js-qty');
            const currentQty = parseInt(qtySpan ? qtySpan.textContent : '0', 10);

            let endpoint = null;
            let body = null;

            const separator = endpointBase.includes('?') ? '&' : '?';

            if (e.target.classList.contains('js-qty-increase')) {
                endpoint = `${endpointBase}${separator}handler=UpdateQuantityJson`;
                body = new URLSearchParams({ menuItemId, quantity: currentQty + 1 });
            } else if (e.target.classList.contains('js-qty-decrease')) {
                endpoint = `${endpointBase}${separator}handler=UpdateQuantityJson`;
                body = new URLSearchParams({ menuItemId, quantity: currentQty - 1 });
            } else if (e.target.classList.contains('js-remove-line')) {
                endpoint = `${endpointBase}${separator}handler=RemoveLineJson`;
                body = new URLSearchParams({ menuItemId });
            }

            if (!endpoint) return;

            try {
                const response = await fetch(endpoint, {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/x-www-form-urlencoded',
                        'RequestVerificationToken': csrfToken
                    },
                    body: body.toString()
                });

                if (!response.ok) {
                    console.error('[CartUi] Update failed:', response.status);
                    return;
                }

                const data = await response.json();
                if (onUpdated) {
                    onUpdated(data);
                }
            } catch (err) {
                console.error('[CartUi] Request error:', err);
            }
        });
    }
};

if (typeof window !== 'undefined') {
    window.CartUi = CartUi;
}
if (typeof module !== 'undefined' && module.exports) {
    module.exports = CartUi;
}

function initCartModal() {
    const csrfToken = document.querySelector('#csrfForm input[name="__RequestVerificationToken"]')?.value || '';
    const cartTableBody = document.getElementById('cartTableBody');
    if (!cartTableBody) return;

    CartUi.attachCartTableListeners(cartTableBody, '/Menu', csrfToken, function (data) {
        CartUi.renderSection('cart', data);
        CartUi.renderSection('checkout', data);
        const hasLines = data.lines && data.lines.length > 0;
        const openBtn = document.getElementById('openConfirmModalBtn');
        if (openBtn) openBtn.disabled = !hasLines || !document.querySelector('input[name="pickupSlotId"]');
    });
}

if (typeof document !== 'undefined') {
    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initCartModal);
    } else {
        initCartModal();
    }
}
