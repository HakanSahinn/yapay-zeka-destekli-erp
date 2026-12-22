import {Route,Routes} from 'react-router-dom';
import {DashboardShell} from './Shell';
import {Masters} from './Masters';
import {StatementPage} from './Statements';

export function DesignPreview(){return <DashboardShell preview><Routes>
 <Route path="/design/products" element={<Masters key="preview-products" kind="products" canWrite={false} preview/>}/>
 <Route path="/design/accounts" element={<Masters key="preview-accounts" kind="accounts" canWrite={false} preview/>}/>
 <Route path="/design/statements/:kind/:id" element={<StatementPage preview/>}/>
</Routes></DashboardShell>;}
