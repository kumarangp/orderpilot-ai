import { lazy, Suspense } from 'react'
import { Navigate, NavLink, Route, Routes } from 'react-router'
import { TraditionalMenu } from './components/TraditionalMenu'
import ManualLayout from './pages/manual/ManualLayout'
import SetupPage from './pages/SetupPage'

// Code splitting: each page is downloaded only when the user opens it.
const ChatPage = lazy(() => import('./pages/ChatPage'))
const ExplorerPage = lazy(() => import('./pages/ExplorerPage'))
const DocumentsPage = lazy(() => import('./pages/DocumentsPage'))
const AuditPage = lazy(() => import('./pages/AuditPage'))   // Day 7
const EvalPage = lazy(() => import('./pages/EvalPage'))     // Day 9

// Day 6: Traditional way (Master, Transactions, Reports)
const CustomersPage = lazy(() => import('./pages/manual/CustomersPage'))
const CustomerFormPage = lazy(() => import('./pages/manual/CustomerFormPage'))
const ItemsPage = lazy(() => import('./pages/manual/ItemsPage'))
const ItemFormPage = lazy(() => import('./pages/manual/ItemFormPage'))
const OrderEntryPage = lazy(() => import('./pages/manual/OrderEntryPage'))
const SalesOrdersPage = lazy(() => import('./pages/manual/SalesOrdersPage'))
const OrderEditPage = lazy(() => import('./pages/manual/OrderEditPage'))   // Day 8
// Named exports: lazy() needs a default, so map each one.
const OrderRegisterPage = lazy(() => import('./pages/manual/ReportPages').then((m) => ({ default: m.OrderRegisterPage })))
const SalesByCustomerPage = lazy(() => import('./pages/manual/ReportPages').then((m) => ({ default: m.SalesByCustomerPage })))
const ManualVsAiPage = lazy(() => import('./pages/manual/ReportPages').then((m) => ({ default: m.ManualVsAiPage })))
const StockReorderPage = lazy(() => import('./pages/manual/ReportPages').then((m) => ({ default: m.StockReorderPage })))

export default function App() {
  return (
    <>
      <nav className="topnav">
        <span className="brand">OrderPilot AI</span>
        <TraditionalMenu />
        <NavLink to="/chat">Ask OrderPilot</NavLink>
        <NavLink to="/explorer">Data explorer</NavLink>
        <NavLink to="/documents">Documents</NavLink>
        <NavLink to="/audit">AI audit</NavLink>
        <NavLink to="/evaluation">AI evaluation</NavLink>
        <NavLink to="/setup">Setup check</NavLink>
      </nav>
      <Suspense fallback={<main><p className="sub">Loading…</p></main>}>
        <Routes>
          <Route path="/" element={<Navigate to="/chat" replace />} />

          {/* Nested routes: ManualLayout draws the sidebar, <Outlet /> shows the child screen */}
          <Route path="/manual" element={<ManualLayout />}>
            <Route index element={<Navigate to="customers" replace />} />
            <Route path="customers" element={<CustomersPage />} />
            <Route path="customers/new" element={<CustomerFormPage />} />
            <Route path="customers/:id" element={<CustomerFormPage />} />
            <Route path="items" element={<ItemsPage />} />
            <Route path="items/new" element={<ItemFormPage />} />
            <Route path="items/:id" element={<ItemFormPage />} />
            <Route path="order-entry" element={<OrderEntryPage />} />
            <Route path="orders" element={<SalesOrdersPage />} />
            <Route path="orders/:id/edit" element={<OrderEditPage />} />
            <Route path="reports/register" element={<OrderRegisterPage />} />
            <Route path="reports/by-customer" element={<SalesByCustomerPage />} />
            <Route path="reports/manual-vs-ai" element={<ManualVsAiPage />} />
            <Route path="reports/stock-reorder" element={<StockReorderPage />} />
          </Route>

          <Route path="/chat" element={<ChatPage />} />
          <Route path="/explorer" element={<ExplorerPage />} />
          <Route path="/documents" element={<DocumentsPage />} />
          <Route path="/audit" element={<AuditPage />} />
          <Route path="/evaluation" element={<EvalPage />} />
          <Route path="/setup" element={<SetupPage />} />
          <Route path="*" element={<main><h1>Page not found</h1></main>} />
        </Routes>
      </Suspense>
    </>
  )
}
