'use strict';

const { describe, it, beforeEach } = require('node:test');
const assert = require('node:assert/strict');

const CartUi = require('../../BistroGo.Web/wwwroot/js/cart.js');

function createMockElement(id = '', textContent = '') {
    const classList = new Set();
    const children = [];
    let _text = textContent;
    let _html = '';

    return {
        id,
        get textContent() { return _text; },
        set textContent(v) {
            _text = String(v);
            _html = _text
                .replace(/&/g, '&amp;')
                .replace(/</g, '&lt;')
                .replace(/>/g, '&gt;')
                .replace(/"/g, '&quot;')
                .replace(/'/g, '&#39;');
        },
        get innerHTML() { return _html; },
        set innerHTML(v) {
            _html = v;
            if (v === '') {
                children.length = 0;
            }
        },
        classList: {
            add: (c) => classList.add(c),
            remove: (c) => classList.delete(c),
            toggle: (c, force) => {
                if (force !== undefined) {
                    if (force) classList.add(c);
                    else classList.delete(c);
                    return force;
                }
                if (classList.has(c)) {
                    classList.delete(c);
                    return false;
                }
                classList.add(c);
                return true;
            },
            contains: (c) => classList.has(c)
        },
        appendChild: (child) => {
            children.push(child);
            return child;
        },
        children,
        setAttribute: (name, val) => {}
    };
}

describe('CartUi - Reusable Cart & Checkout Interactions', () => {
    beforeEach(() => {
        global.document = {
            createElement: (tag) => createMockElement(tag),
            getElementById: () => null
        };
    });

    it('escapes special HTML characters', () => {
        assert.equal(CartUi.escapeHtml('<script>alert("x")</script>'), '&lt;script&gt;alert(&quot;x&quot;)&lt;/script&gt;');
        assert.equal(CartUi.escapeHtml('Bistro & Bar'), 'Bistro &amp; Bar');
    });

    it('renders line items into a tbody element', () => {
        const tbody = createMockElement('cartTableBody');
        const lines = [
            { menuItemId: 1, itemName: 'Burger', unitPrice: 10.5, quantity: 2, total: 21.0 },
            { menuItemId: 2, itemName: 'Fries', unitPrice: 4.0, quantity: 1, total: 4.0 }
        ];

        CartUi.renderLineItems(tbody, lines);

        assert.equal(tbody.children.length, 2);
        assert.match(tbody.children[0].innerHTML, /Burger/);
        assert.match(tbody.children[0].innerHTML, /\$10\.50/);
        assert.match(tbody.children[0].innerHTML, />2</);
        assert.match(tbody.children[0].innerHTML, /\$21\.00/);
        assert.match(tbody.children[0].innerHTML, /js-remove-line/);
    });

    it('updates totals for subtotal, tax, discount, and total', () => {
        const elements = {
            cartSubtotal: createMockElement('cartSubtotal'),
            cartDiscountRow: createMockElement('cartDiscountRow'),
            cartDiscount: createMockElement('cartDiscount'),
            cartTax: createMockElement('cartTax'),
            cartTotal: createMockElement('cartTotal')
        };
        elements.cartDiscountRow.classList.add('d-none');

        global.document.getElementById = (id) => elements[id] || null;

        const dataWithDiscount = {
            subtotal: 50.0,
            discountAmount: 10.0,
            tax: 3.2,
            total: 43.2
        };

        CartUi.updateTotals('cart', dataWithDiscount);

        assert.equal(elements.cartSubtotal.textContent, '$50.00');
        assert.equal(elements.cartDiscount.textContent, '-$10.00');
        assert.equal(elements.cartDiscountRow.classList.contains('d-none'), false);
        assert.equal(elements.cartTax.textContent, '$3.20');
        assert.equal(elements.cartTotal.textContent, '$43.20');

        // Test without discount
        const dataWithoutDiscount = {
            subtotal: 20.0,
            discountAmount: 0.0,
            tax: 1.6,
            total: 21.6
        };

        CartUi.updateTotals('cart', dataWithoutDiscount);

        assert.equal(elements.cartSubtotal.textContent, '$20.00');
        assert.equal(elements.cartDiscountRow.classList.contains('d-none'), true);
        assert.equal(elements.cartTax.textContent, '$1.60');
        assert.equal(elements.cartTotal.textContent, '$21.60');
    });

    it('updates ticker and menu badges', () => {
        const ticker = createMockElement('cartTicker');
        const menuBadge = createMockElement('menuCartBadge');

        global.document.getElementById = (id) => {
            if (id === 'cartTicker') return ticker;
            if (id === 'menuCartBadge') return menuBadge;
            return null;
        };

        CartUi.updateBadges(5);
        assert.equal(ticker.textContent, '5');
        assert.equal(ticker.classList.contains('d-none'), false);
        assert.equal(menuBadge.textContent, '5');
        assert.equal(menuBadge.classList.contains('d-none'), false);

        CartUi.updateBadges(0);
        assert.equal(ticker.textContent, '0');
        assert.equal(ticker.classList.contains('d-none'), true);
        assert.equal(menuBadge.textContent, '0');
        assert.equal(menuBadge.classList.contains('d-none'), true);
    });

    it('renders section and toggles table vs empty state', () => {
        const table = createMockElement('checkoutTable');
        const emptyState = createMockElement('checkoutEmptyState');
        const tableBody = createMockElement('checkoutTableBody');
        const itemCount = createMockElement('checkoutItemCount');
        const subtotal = createMockElement('checkoutSubtotal');
        const total = createMockElement('checkoutTotal');

        global.document.getElementById = (id) => {
            const map = {
                checkoutTable: table,
                checkoutEmptyState: emptyState,
                checkoutTableBody: tableBody,
                checkoutItemCount: itemCount,
                checkoutSubtotal: subtotal,
                checkoutTotal: total
            };
            return map[id] || null;
        };

        // When lines are present
        CartUi.renderSection('checkout', {
            lines: [{ menuItemId: 1, itemName: 'Pizza', unitPrice: 15.0, quantity: 2, total: 30.0 }],
            itemCount: 2,
            subtotal: 30.0,
            discountAmount: 0.0,
            tax: 2.4,
            total: 32.4
        });

        assert.equal(table.classList.contains('d-none'), false);
        assert.equal(emptyState.classList.contains('d-none'), true);
        assert.equal(tableBody.children.length, 1);
        assert.equal(itemCount.textContent, '2 items');

        // When cart is empty
        CartUi.renderSection('checkout', {
            lines: [],
            itemCount: 0,
            subtotal: 0.0,
            discountAmount: 0.0,
            tax: 0.0,
            total: 0.0
        });

        assert.equal(table.classList.contains('d-none'), true);
        assert.equal(emptyState.classList.contains('d-none'), false);
        assert.equal(tableBody.children.length, 0);
        assert.equal(itemCount.textContent, '0 items');
    });
});
