import { Routes, Route, Navigate } from 'react-router-dom'
import { Toaster } from 'react-hot-toast'
import Login from './pages/Login'
import Register from './pages/Register'
import UserHome from './pages/UserHome'
import AdminHome from './pages/AdminHome'
import Products from './pages/Products'
import Cart from './pages/Cart'
import ProtectedRoute from './components/ProtectedRoute'
import Checkout from './pages/Checkout'
import OrderHistory from './pages/OrderHistory'
import ProductDetail from './pages/ProductDetail'

import Wishlist from './pages/Wishlist'
import NotificationListener from './components/NotificationListener'

function App() {
  return (
    <>
      <Toaster position="top-right" />
      <NotificationListener />
      <Routes>
        <Route path="/" element={<Navigate to="/login" replace />} />
        <Route path="/login" element={<Login />} />
        <Route path="/register" element={<Register />} />

        {/* ---------- Customer pages (role = User) ---------- */}
        <Route
          path="/user-home"
          element={
            <ProtectedRoute role="User">
              <UserHome />
            </ProtectedRoute>
          }
        />

        <Route path="/products" element={<ProtectedRoute role="User"><Products /></ProtectedRoute>} />
        <Route path="/products/:id" element={<ProtectedRoute role="User"><ProductDetail /></ProtectedRoute>} />
        <Route path="/cart" element={<ProtectedRoute role="User"><Cart /></ProtectedRoute>} />
        <Route path="/checkout" element={<ProtectedRoute role="User"><Checkout /></ProtectedRoute>} />
        <Route path="/wishlist" element={<ProtectedRoute role="User"><Wishlist /></ProtectedRoute>} />
        <Route path="/orders" element={<ProtectedRoute role="User"><OrderHistory /></ProtectedRoute>} />

        {/* ---------- Admin pages (role = Admin) ---------- */}
        <Route
          path="/admin-home"
          element={
            <ProtectedRoute role="Admin">
              <AdminHome />
            </ProtectedRoute>
          }
        />

        
      </Routes>
    </>
  )
}

export default App