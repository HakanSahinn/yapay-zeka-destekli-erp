import {expect,it,vi} from 'vitest';
import {render,screen} from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import {MemoryRouter} from 'react-router-dom';
import {App} from './App';

const signin=vi.hoisted(()=>vi.fn());
vi.mock('./auth',()=>({auth:async()=>({getUser:async()=>null,signinRedirect:signin}),renewAccessToken:vi.fn()}));

it('giriş ekranı kurum girişine yönlendirir, ulaşılamazsa bunu söyler',async()=>{
 render(<MemoryRouter><App/></MemoryRouter>);
 expect(await screen.findByRole('heading',{name:'Hesabınıza giriş yapın'})).toBeVisible();
 expect(screen.getByText(/^Örnek veri/)).toBeVisible();
 signin.mockRejectedValueOnce(new Error('kapalı'));
 await userEvent.click(screen.getByRole('button',{name:'Güvenli giriş'}));
 expect(await screen.findByRole('alert')).toHaveTextContent('Giriş sayfasına ulaşılamadı');
 signin.mockReturnValueOnce(new Promise(()=>{}));
 await userEvent.click(screen.getByRole('button',{name:'Güvenli giriş'}));
 expect(await screen.findByRole('button',{name:'Yönlendiriliyor…'})).toBeDisabled();
});
