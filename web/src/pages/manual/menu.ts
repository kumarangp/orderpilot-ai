// The Traditional way menu: three groups, used by the top-bar dropdown AND the left sidebar,
// so both always list the same screens.
export const MANUAL_MENU = [
  {
    group: 'Master',
    links: [
      { to: '/manual/customers', label: 'Customers' },
      { to: '/manual/items', label: 'Items' },
    ],
  },
  {
    group: 'Transactions',
    links: [
      { to: '/manual/order-entry', label: 'Sales order entry' },
      { to: '/manual/orders', label: 'Sales orders' },
    ],
  },
  {
    group: 'Reports',
    links: [
      { to: '/manual/reports/register', label: 'Order register' },
      { to: '/manual/reports/by-customer', label: 'Sales by customer' },
      { to: '/manual/reports/manual-vs-ai', label: 'Manual vs AI' },
      { to: '/manual/reports/stock-reorder', label: 'Stock reorder' },
    ],
  },
] as const
